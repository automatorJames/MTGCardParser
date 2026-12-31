using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// What the evaluation's plain counts of creatures and of cards in hand don't see: a creature that is on the battlefield and does
/// nothing there, and a card in exile that is as good as in hand.
/// </summary>
public static class Standing
{
    /// <summary>A creature with less than this share of its worth left is out of the game for now: it isn't counted in the clock.</summary>
    public const double HeldDown = 0.5;

    /// <summary>
    /// What is left of a creature's worth. Tapped and never untapping (Stay Hidden, Stay Silent), next to nothing: Vanish from Sight
    /// and Unable to Scream were spent on creatures so held, which had counted in full, the damage they would never deal too.
    /// Unable to attack or block for now (Patchwork Beastie, a 3/3 until there is delirium) or for good, about a third. Stunned, the
    /// less the longer it lasts. With no power and its abilities taken (Unable to Scream), a third: it had been given Final Vengeance too.
    /// </summary>
    public static double Share(GameState state, GameObject creature, Characteristics traits)
    {
        if (creature.Tapped && Game.StaysTapped(state, creature))
            return 0.15;
        if ((traits.Rules.Count > 0 || traits.Cant("Attack")) && !CombatPlans.May(state, creature, traits, "Attack") && !CombatPlans.May(state, creature, traits, "Block"))
            return 0.35;
        if (traits is { LostAbilities: true, Power: <= 0 })
            return 0.35;
        return creature.Tapped && creature.CountersOf("stun") is > 0 and var stunned ? Math.Max(0.3, 0.85 - 0.15 * stunned) : 1;
    }

    /// <summary>
    /// The cards a player may still play from exile after this turn, in cards in hand: those its lands can pay for in one turn, the
    /// cheapest first and one land, nearly a card each; the rest little (they're gone before there is mana for them). Without it, "exile the top two cards of your library,
    /// you may play them until the end of your next turn" was three mana for nothing.
    /// </summary>
    public static double Playable(GameState state, PlayerId player)
    {
        if (state.PermissionList.Count == 0)
            return 0;
        var cards = Game.Permitted(state, player)
            .Where(x => x.Card.Zone == Zone.Exile && (x.Permission.ExpiresAfterTurn is not { } last || last > state.Turn && !(last == Interpreter.UntilNextEndStepOf(player) && state.ActivePlayer == player && state.Step < Step.End))
                && (x.Permission.ThroughCombatAfter is not { } through || through.Whose == player && (state.ActivePlayer != player || state.Turn == through.Turn)))
            .DistinctBy(x => x.Card.Id).ToList();
        if (cards.Count == 0)
            return 0;
        var mana = state.Battlefield.Count(x => x.Controller == player && x.Card.IsLand && !x.FaceDown);
        var (worth, land) = (0.0, false);
        foreach (var (permission, card) in cards.OrderBy(x => x.Card.Card.ManaCost.ManaValue))
        {
            var cost = permission.Free ? 0 : card.Card.ManaCost.ManaValue;
            var fits = card.Card.IsLand ? !land : cost <= mana;
            worth += fits ? 0.8 : 0.1;
            if (card.Card.IsLand)
                land = true;
            else if (fits)
                mana -= cost;
        }
        return worth;
    }

    /// <summary>
    /// What a face-down creature may be turned up to, over the 2/2 it is: some of the difference to the creature it hides, once its
    /// controller has or is about to have the mana. (In a rollout the opponent's is one dealt at random, as their hand is.)
    /// </summary>
    public static double Hidden(GameState state, GameObject creature)
    {
        if (Game.PrintedFaceUpMana(creature) is not { } cost || !creature.Card.IsCreature)
            return 0;
        var lands = state.Battlefield.Count(x => x.Controller == creature.Controller && x.Card.IsLand && !x.FaceDown);
        return (cost.ManaValue <= lands ? 0.5 : cost.ManaValue <= lands + 2 ? 0.25 : 0) * Math.Max(0, Spending.Printed(creature.Card) - 1.4);
    }

    /// <summary>
    /// What a permanent's static abilities make of the rest of the battlefield, in creatures' worth to its controller: their creatures as they are, less as
    /// they would be without it, and the other player's the other way round. As a target it had counted for its own body only: The Swarmweaver, a 2/3 whose
    /// two Insects are 2/2 fliers with deathtouch by it and 1/1s without, came after both, and wasn't even tried.
    /// </summary>
    public static double Lent(GameState state, GameObject permanent)
    {
        if (permanent.Zone != Zone.Battlefield || permanent.PhasedOut || !Characteristics.AbilitiesOf(state, permanent).OfType<MTGRulesIR.Model.StaticAbility>().Any())
            return 0;
        var without = state.WithObject(permanent with { Zone = Zone.Exile });
        static double Worth(GameState at, ObjectId id) => at.Object(id) is { } obj && Characteristics.Of(at, obj) is { IsCreature: true } traits ? EvaluationTerms.CreatureValue(obj, traits) : 0;
        var lent = 0.0;
        foreach (var other in state.Battlefield.Where(x => x.Id != permanent.Id && !x.PhasedOut).ToList())
            lent += (Worth(state, other.Id) - Worth(without, other.Id)) * (other.Controller == permanent.Controller ? 1 : -1);
        return lent;
    }

    /// <summary>The targets of what takes a permanent away, or its abilities, with what each of the opponent's lends the others (<see cref="Lent"/>), best first; the same list where none lends anything.</summary>
    public static List<(TargetRef Target, double Score)> WithLent(GameState state, ChooseTargets prompt, List<(TargetRef Target, double Score)> ranked)
    {
        if (ranked.Count < 2 || TargetIntent.Of(state, prompt).Intent != Intent.Harm)
            return ranked;
        double Lost(TargetRef target) => target.Object is { } id && state.Object(id) is { Zone: Zone.Battlefield } obj && obj.Controller != prompt.Player
            && Lent(state, obj) is not 0 and var lent && TargetIntent.Ends(state, prompt, obj) ? lent : 0;
        var lost = ranked.Select(x => x.Score > 0 ? Lost(x.Target) : 0).ToList();
        return lost.All(x => x == 0) ? ranked : ranked.Select((x, i) => lost[i] == 0 ? x : (x.Target, Math.Max(0.01, x.Score + lost[i]))).OrderByDescending(x => x.Item2).ToList();
    }

    /// <summary>A harmful effect's targets with the opponent's creatures that are held down already last among those worth hitting.</summary>
    public static List<(TargetRef Target, double Score)> HeldLast(GameState state, ChooseTargets prompt, List<(TargetRef Target, double Score)> ranked)
    {
        double Share(TargetRef target) => target.Object is { } id && state.Object(id) is { Zone: Zone.Battlefield } obj && obj.Controller != prompt.Player
            && Characteristics.Of(state, obj) is { IsCreature: true } traits ? Standing.Share(state, obj, traits) : 1;
        if (!ranked.Any(x => x.Score > 0 && Share(x.Target) < HeldDown) || TargetIntent.Of(state, prompt).Intent != Intent.Harm)
            return ranked;
        return ranked.Select(x => x.Score > 0 && Share(x.Target) is < HeldDown and var share ? (x.Target, share * x.Score) : x).OrderByDescending(x => x.Item2).ToList();
    }
}
