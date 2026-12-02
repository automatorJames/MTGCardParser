using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Search;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// Plays by rules of thumb, fast enough to play both sides of a search's rollouts, and a better fallback than
/// <see cref="RandomAgent"/> for the decisions a search doesn't make:
/// <list type="bullet">
/// <item>On its own main phase it plays a land, then casts the costliest spell it can; at other times it casts an
/// instant now and then. It activates abilities other than mana abilities now and then, a few times a turn at most.</item>
/// <item>Targets go where the effect wants them (<see cref="TargetIntent"/>): harm at the opponents' most valuable things
/// (damage at a creature it kills, or at a player it kills), help at its own. When the effect is unknown, the opponents'
/// things for "choose a target" and its own otherwise, as the random agent does.</item>
/// <item>It discards and sacrifices its least valuable cards; it attacks and blocks sensibly
/// (<see cref="CombatPlans.SensibleAttack"/>, <see cref="CombatPlans.Sensible"/>), with an occasional extra attacker.</item>
/// </list>
/// Seeded and a little random, so rollouts from the same position differ.
/// </summary>
public sealed class HeuristicAgent(int seed, double instantChance = 0.25, double abilityChance = 0.25, double extraAttackerChance = 0.1) : IDecisionMaker
{
    readonly Random _rng = new(seed);
    readonly Dictionary<(int Turn, ObjectId Source, int Index), int> _activated = [];
    const int RepeatsPerTurn = 4;

    public DecisionResponse Decide(GameState state, Decision decision) =>
        decision switch
        {
            ChooseAction action => Act(state, action),
            ChooseTargets targets => DecisionResponse.Of(Targets(state, targets)),
            ChooseAttackers attackers => DecisionResponse.Of(Attack(state, attackers)),
            ChooseBlockers blockers => new DecisionResponse(Blocks: Block(state, blockers)),
            YesNo => new DecisionResponse(Yes: _rng.NextDouble() < 0.8),
            ChooseOne one => DecisionResponse.Choose(_rng.Next(one.Options.Count)),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            _ => new DecisionResponse(),
        };

    DecisionResponse Act(GameState state, ChooseAction action)
    {
        var me = action.Player;
        var options = action.Options;
        var mainPhase = state.ActivePlayer == me && state.IsMainPhase && state.StackIsEmpty;
        if (mainPhase && options.FindIndex(x => x is PlayLand) is var land and >= 0)
            return DecisionResponse.Choose(land);

        var spells = Enumerable.Range(0, options.Count).Where(i => options[i] is CastSpell).ToList();
        if (spells.Count > 0 && (mainPhase || _rng.NextDouble() < instantChance))
            return DecisionResponse.Choose(spells.OrderByDescending(i => Cost(state, options[i])).ThenBy(_ => _rng.Next()).First());

        var abilities = Enumerable.Range(0, options.Count)
            .Where(i => options[i] is TurnFaceUp || options[i] is ActivateAbility a && !IsManaAbility(state, a) && _activated.GetValueOrDefault((state.Turn, a.Source, a.Index)) < RepeatsPerTurn)
            .ToList();
        if (abilities.Count > 0 && _rng.NextDouble() < abilityChance)
        {
            var pick = abilities[_rng.Next(abilities.Count)];
            if (options[pick] is ActivateAbility chosen)
                _activated[(state.Turn, chosen.Source, chosen.Index)] = _activated.GetValueOrDefault((state.Turn, chosen.Source, chosen.Index)) + 1;
            return DecisionResponse.Choose(pick);
        }
        return DecisionResponse.Pass;
    }

    static int Cost(GameState state, LegalAction action) => action is CastSpell cast ? state.Object(cast.Card)?.Card.ManaCost.ManaValue ?? 0 : 0;

    static bool IsManaAbility(GameState state, ActivateAbility action) =>
        state.Object(action.Source) is { } source && Characteristics.AbilitiesOf(state, source) is var abilities
        && action.Index >= 0 && action.Index < abilities.Count && MTGRulesIR.Lowering.NodeWalker.Nodes(abilities[action.Index]).Any(n => n is AddMana);

    IEnumerable<TargetRef> Targets(GameState state, ChooseTargets targets)
    {
        var score = Scorer(state, targets);
        var ranked = targets.Candidates.Select(x => (Target: x, Score: score(x))).OrderByDescending(x => x.Score).ThenBy(_ => _rng.Next()).ToList();
        // Up to the most allowed, but past the least required only those worth choosing.
        return ranked.Where((x, i) => i < targets.Min || i < targets.Max && x.Score > 0).Select(x => x.Target).ToList();
    }

    /// <summary>The candidates best first, ties in the order offered: for a search choosing among the likeliest targets.</summary>
    public static List<(TargetRef Target, double Score)> Rank(GameState state, ChooseTargets targets)
    {
        var score = Scorer(state, targets);
        return targets.Candidates.Select(x => (x, score(x))).OrderByDescending(x => x.Item2).ToList();
    }

    /// <summary>How good each candidate is to choose: by what the effect does to it when that's known, else by the prompt.</summary>
    static Func<TargetRef, double> Scorer(GameState state, ChooseTargets targets)
    {
        var me = targets.Player;
        var purpose = targets.Prompt == "Choose a target" ? TargetIntent.Of(state, targets) : TargetPurpose.Unknown;
        Func<TargetRef, double> score;
        if (purpose.Intent != Intent.Unknown)
            score = x => Aim(state, me, x, purpose);
        else if (targets.Prompt.StartsWith("Choose a target", StringComparison.OrdinalIgnoreCase))
            // Unknown effect: the opponents' things, the more valuable first, as most targeted effects are hostile.
            score = x => Mine(state, x, me) ? -1 - Worth(state, x) : 1 + Worth(state, x);
        else if (IsLoss(targets.Prompt))
            // Discarding, sacrificing, tapping for a cost: its least valuable things first.
            score = x => -Worth(state, x, discarding: true);
        else
            // Searching, choosing cards, choosing for its own effect: its own things, the most valuable first.
            score = x => (Mine(state, x, me) ? 1 : -1) * (1 + Worth(state, x));
        return score;
    }

    static bool IsLoss(string prompt) =>
        prompt.Contains("Discard", StringComparison.OrdinalIgnoreCase) || prompt.Contains("Sacrifice", StringComparison.OrdinalIgnoreCase)
        || prompt.Contains("sacrifice", StringComparison.Ordinal) || prompt is "Tap" || prompt.StartsWith("Exploit") || prompt.StartsWith("Emerge");

    /// <summary>How good a target is for an effect that harms or helps it.</summary>
    static double Aim(GameState state, PlayerId me, TargetRef target, TargetPurpose purpose)
    {
        var harm = purpose.Intent == Intent.Harm;
        if (target.IsPlayer)
        {
            var player = state.Player(target.Player.Value);
            var mine = target.Player == me;
            if (harm && !mine && purpose.Damage is { } damage && damage >= player.Life)
                return 100;
            // Damage to a player is a fair use when no creature is worth it; anything else at a player is a guess.
            return (mine ? -1 : 1) * (harm ? 1 : -1) * (purpose.Damage is { } d ? 0.4 * d : 0.5);
        }
        var worth = Worth(state, target);
        var ours = Mine(state, target, me);
        if (!harm)
            return ours ? 1 + worth : -1 - worth;
        if (ours)
            return -5 - worth;
        // Damage that doesn't kill the creature is mostly wasted.
        if (purpose.Damage is { } amount && target.IsObject && state.Object(target.Object.Value) is { } obj && Characteristics.Of(state, obj) is { IsCreature: true } traits
            && traits.Toughness - obj.Damage > amount)
            return 0.2 * worth;
        return 1 + worth;
    }

    /// <summary>What a target is worth to whoever has it: a creature by the evaluation, a land less than other permanents, a spell on the stack a little.</summary>
    static double Worth(GameState state, TargetRef target, bool discarding = false)
    {
        if (target.IsPlayer)
            return 0;
        if (target.IsAbility)
            return 1;
        if (state.Object(target.Object.Value) is not { } obj)
            return 0;
        if (obj.Zone is not Core.Zone.Battlefield)
        {
            // A card: lands are worth least once there are plenty in play, the costliest spells least when mana is short.
            var lands = state.Battlefield.Count(x => x.Controller == obj.Owner && x.Card.IsLand);
            if (obj.Card.IsLand)
                return lands >= 5 ? 0.2 : 1.5;
            var cost = obj.Card.ManaCost.ManaValue;
            return discarding && cost > lands + 2 ? 0.3 : 1 + 0.1 * cost;
        }
        var traits = Characteristics.Of(state, obj);
        return traits.IsCreature ? EvaluationTerms.CreatureValue(obj, traits) : traits.Types.Contains("Land") ? 0.8 : 1 + 0.25 * obj.Card.ManaCost.ManaValue;
    }

    static bool Mine(GameState state, TargetRef target, PlayerId me) =>
        target.IsPlayer ? target.Player == me
        : target.IsAbility ? state.Stack.FirstOrDefault(x => x.Id == target.Ability)?.Controller == me
        : state.Object(target.Object.Value) is { } obj && (obj.Zone == Core.Zone.Battlefield || obj.Zone == Core.Zone.Stack ? obj.Controller == me : obj.Owner == me);

    IEnumerable<ObjectId> Attack(GameState state, ChooseAttackers attackers)
    {
        var plan = CombatPlans.SensibleAttack(state, attackers.Player, attackers.Candidates);
        return attackers.Candidates.Where(id => plan.Contains(id) || _rng.NextDouble() < extraAttackerChance).ToList();
    }

    static ImmutableList<(ObjectId, ObjectId)> Block(GameState state, ChooseBlockers blockers)
    {
        var used = new HashSet<ObjectId>();
        return CombatPlans.Sensible(state, blockers.Player).Where(x => blockers.LegalBlocks.Contains(x) && used.Add(x.Item1)).ToImmutableList();
    }
}
