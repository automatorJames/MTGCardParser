using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

/// <summary>Plays that are plain waste as the position stands, which rollouts of a turn or two score as high as any other: what they use up is mana or a card, whose worth shows later.</summary>
public sealed partial class SearchAgent
{
    /// <summary>
    /// The haste creature to cast before combat where the bot would pass, when it takes nothing by that: every other spell and door it could pay for now it still can afterwards, and any instant in
    /// hand too. Null otherwise. Clockwork Percussionist, the one card the last mana paid for, waited for the second main phase with the attack free: untapped, it counted for more in the
    /// rollouts, whose opponent sent nothing into two blockers. Cast first, whether it attacks is still to be chosen. (With no instant in hand at all, passing isn't among the plans.)
    /// </summary>
    public Plan HasteFirst(Game game, ChooseAction action, Plan best, List<Plan> plans)
    {
        var (state, me) = (game.State, action.Player);
        if (state.ActivePlayer != me || state.Step != Step.Main1 || !state.StackIsEmpty || action.Options[best.Action] is not PassPriority)
            return null;
        var mana = Restraint.ManaAvailable(state, me);
        foreach (var plan in plans.Where(p => action.Options[p.Action] is CastSpell cast && CastFace(state, cast) is { IsCreature: true } face && face.Keywords.Contains("Haste") && !face.Keywords.Contains("Flash")).OrderByDescending(p => _means.Where(x => ReferenceEquals(x.Plan, p)).Select(x => x.Mean).DefaultIfEmpty(-1).First()))
        {
            var cast = (CastSpell)action.Options[plan.Action];
            // (A counterspell isn't among the options with nothing to counter: by its cost alone.)
            var held = state.Player(me).Hand.Where(x => x != cast.Card).Select(state.Object).Where(x => x is not null && (x.Card.IsInstant || x.Card.Keywords.Contains("Flash"))).Select(x => x.Card.ManaCost.ManaValue).Where(x => x <= mana).DefaultIfEmpty(0).Max();
            if (mana - DeployCost(state, cast) >= held && Settling(game, me, plan) is { } settled
                && !action.Options.Where(x => x is CastSpell or UnlockDoor && x != cast).Select(x => Key(state, x)).Where(x => x != Key(state, cast)).Except(settled.Options.Select(x => Key(settled.State, x))).Any())
                return plan;
        }
        return null;
    }

    /// <summary>
    /// Whether the plan pays for putting an equipment on a creature that gets nothing by it as things stand: Chainsaw, +X/+0 for its counters, went for {3} onto a 1/1 with no counter
    /// on it, and with the two mana left the bot could cast Hand That Feeds or hold its trick, not both. Before combat it can wait for the second main phase, by when a creature may
    /// have died; then it is waste only if a spell that could be cast no longer can.
    /// </summary>
    static bool WornForNothing(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan)
    {
        var state = game.State;
        if (state.ActivePlayer != me || !state.IsMainPhase || !state.StackIsEmpty || actions[plan.Action] is not ActivateAbility action || state.Object(action.Source) is not { Zone: MTGEngine.Core.Zone.Battlefield } equipment)
            return false;
        var abilities = Characteristics.AbilitiesOf(state, equipment);
        if (abilities.ElementAtOrDefault(action.Index) is not ActivatedAbility { Effect: Attach { Attachment: Self } }
            // (One that watches its bearer, "whenever equipped creature attacks", gives it something.)
            || abilities.OfType<TriggeredAbility>().Any(x => x.Trigger is ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Attached } })
            || Settling(game, me, plan) is not { } settled || settled.State.Object(action.Source) is not { AttachedTo: { } on } || settled.State.Object(on) is not { } bearer || state.Object(on) is not { } before
            || Board(state) != Board(settled.State))
            return false;
        var (was, now) = (Characteristics.Of(state, before), Characteristics.Of(settled.State, bearer));
        if (was.Abilities.Count != now.Abilities.Count || was.Types.Count != now.Types.Count || new[] { "Attack", "Block", "BeBlocked" }.Any(x => was.Cant(x) != now.Cant(x)))
            return false;
        return state.Step == Step.Main1 || actions.OfType<CastSpell>().Select(x => Key(state, x)).Except(settled.Options.Select(x => Key(settled.State, x))).Any();
    }

    /// <summary>
    /// The permanents in hand that <paramref name="land"/> once played pays for, and that can't be cast yet: Gremlin Tamer, which makes a creature for each Aura, waited for its Plains
    /// while the Aura it would have seen was cast. (Not an Aura or what is turned away anyway: what they'd be cast at isn't asked here.)
    /// </summary>
    static IEnumerable<(string Key, Plan Plan, string Told)> PaidByTheLand(Game game, ChooseAction action, Plan land)
    {
        if (Settling(game, action.Player, land) is not { } settled)
            yield break;
        var now = action.Options.Select(x => Key(game.State, x)).ToHashSet();
        for (var i = 0; i < settled.Options.Count; i++)
            if (settled.Options[i] is CastSpell { Free: false } cast && Key(settled.State, cast) is var key && now.Add(key) && CastFace(settled.State, cast) is { IsPermanentCard: true, IsLand: false, IsAura: false } face
                && !face.Keywords.Contains("Flash") && !Restraint.DuplicateLegend(settled.State, action.Player, cast) && !Restraint.FindsNothing(settled.State, action.Player, cast) && !Restraint.ArrivesIdle(settled.State, action.Player, cast, true))
                yield return (key, new Plan(i), new Plan(i).Describe(settled.State, settled.Options));
    }

    /// <summary>
    /// Whether the action discards a card for a land from the library (landcycling) that its player has no need of: the lands in play pay for that card and for every other spell in hand,
    /// the colours too. Shepherding Spirits, a 4/5 flier for six, was given up for a Plains with eight lands in play and one in hand: over the rollouts' turns the mana would else have gone
    /// unused, and what the card is worth cast shows later. Not where the graveyard has a use for it: a spell in hand, or one with flashback, that returns creatures for clearly less than this one costs, or delirium.
    /// </summary>
    static bool LandForNothing(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not ActivateAbility cycle || state.Object(cycle.Source) is not { Zone: MTGEngine.Core.Zone.Hand } card || card.Card.IsLand
            || Characteristics.AbilitiesOf(state, card).ElementAtOrDefault(cycle.Index) is not ZoneAbility { Ability: { Effect: SearchLibrary search } ability } || !ability.Costs.Any(x => x is DiscardThis { Cycling: true })
            || !search.Wanted.OfType<ObjectSelector>().Any(x => x.Filter is { } wanted && ((wanted.Kinds ?? []).Any(k => k.Value == "Land" || k.Vocabulary == "LandType") || (wanted.Qualifiers ?? []).Any(q => !q.Negated && (q.Quality == "Land" || q.Vocabulary == "LandType")))))
            return false;
        var lands = state.Battlefield.Where(x => x.Controller == me && Characteristics.Of(state, x).Types.Contains("Land")).Select(x => HeuristicAgent.LandColors(x.Card).Colors).ToList();
        var held = state.Player(me).Hand.Select(state.Object).Where(x => x is { Card.IsLand: false }).Select(x => x.Card).ToList();
        bool Paid(ManaCost cost) => cost.ManaValue <= lands.Count && cost.Colored.All(x => lands.Count(l => l.Contains(x.Key)) >= x.Value) && cost.Hybrid.All(h => lands.Any(l => h.Any(l.Contains)));
        // (What returns it for hardly less than it costs is better spent on another: Emerge from the Cocoon, five mana for the six of the Spirits.)
        int Again(GameObject x) => x.Card.Abilities.OfType<KeywordLine>().SelectMany(l => l.Keywords).Where(k => k.Keyword == "Flashback").Select(k => k.Cost is PayMana paid ? ManaCost.Parse(string.Concat(paid.Symbols)).ManaValue : 0).DefaultIfEmpty(int.MaxValue).Min();
        bool Returned(int cost) => cost <= card.Card.ManaCost.ManaValue - 2;
        return held.All(x => Paid(x.ManaCost))
            && !held.Any(x => CardRoles.Reanimates(x) && Returned(x.ManaCost.ManaValue))
            && !state.Player(me).Graveyard.Select(state.Object).Any(x => x is not null && CardRoles.Reanimates(x.Card) && Returned(Again(x)))
            && !held.Concat(state.Battlefield.Where(x => x.Controller == me && !x.FaceDown).Select(x => x.Card)).Any(CardRoles.CountsCardTypes);
    }
}
