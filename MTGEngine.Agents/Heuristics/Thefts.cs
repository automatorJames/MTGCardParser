using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// Creatures that change hands. What helps a creature an opponent's spell or ability on the stack is about to take control of helps the opponent: in answer to Ray of Command on its Lhurgoyf
/// Search cast Fanatical Fever (+3/+0 and trample) on it, and was attacked by a 6/4. And what is borrowed for a turn is given up, by a player who has a use for that, once it has attacked.
/// </summary>
public static class Thefts
{
    /// <summary>The opponent's spell or ability on the stack that will take control of the creature, and whether it is for more than the turn; null where none will.</summary>
    static (StackItem By, bool Targets, bool ForGood)? Taking(GameState state, PlayerId me, GameObject creature)
    {
        if (creature.Controller != me)
            return null;
        foreach (var item in state.Stack)
        {
            if (item.Controller == me)
                continue;
            var aimed = item.Targets.Any(x => x.Object == creature.Id);
            // ("You control enchanted creature.")
            if (aimed && item.Spell is { } cast && state.Object(cast) is { Card: { IsAura: true } aura } && aura.Abilities.SelectMany(NodeWalker.Nodes).Any(x => x is GainControl { Objects: ObjectSelector { Quantifier: Quantifier.Attached } }))
                return (item, true, true);
            var nodes = item.Effects.SelectMany(NodeWalker.Nodes).ToList();
            if (aimed && nodes.Any(x => x is ExchangeControl))
                return (item, true, true);
            foreach (var gain in nodes.OfType<GainControl>().Where(x => x.Player is PlayerSelector { Kind: PlayerKind.You }))
                // ("Untap target creature an opponent controls and gain control of it.")
                if ((gain.Objects is Reference { Binding: { } binding } ? nodes.OfType<ObjectSelector>().FirstOrDefault(x => x.Binding == binding) : gain.Objects) is ObjectSelector what
                    && (what.Quantifier == Quantifier.Target ? aimed : what.Quantifier is Quantifier.All or Quantifier.Each)
                    && (what.Filter is null || Filters.Matches(state, what.Filter, creature, item.Controller, item.Source ?? item.Spell)))
                    return (item, aimed, gain.Duration is not UntilPhase { Phase.Phase: "EndOfTurn" });
        }
        return null;
    }

    /// <summary>
    /// Whether the help (a spell's abilities, an ability, an effect) would go to whoever is about to take the creature, and do nothing against that: not what makes the theft fail (hexproof, shroud, protection, a
    /// power the theft doesn't reach), nor what leaves something behind as it dies, nor what the creature still has once it comes back; nor while something else is aimed at it too.
    /// </summary>
    public static bool HelpsTheThief(GameState state, PlayerId me, GameObject creature, IEnumerable<IrNode> help, bool lasts = false)
    {
        if (state.Stack.Count == 0 || Taking(state, me, creature) is not { } taking || lasts && !taking.ForGood
            || state.Stack.Any(x => x.Id != taking.By.Id && x.Controller != me && x.Targets.Any(t => t.Object == creature.Id)))
            return false;
        var nodes = help.SelectMany(NodeWalker.Nodes).ToList();
        return !nodes.Any(x => x is ObjectEvent { Events: var events } && events.Contains("Dies") || x is KeywordInstance { Keyword: "Undying" or "Persist" }) && !Foils(taking.By, taking.Targets, nodes);
    }

    static bool Foils(StackItem theft, bool targets, List<IrNode> help) =>
        targets && help.Any(x => x is CantBeTargeted or KeywordInstance { Keyword: "Hexproof" or "Shroud" or "Protection" })
        // ("Gain control of target creature with power less than or equal to the number of creatures you control.")
        || help.Any(x => x is Pump { Power: not null } or Pump { Toughness: not null } or PutCounters or SetStats)
            && theft.Effects.SelectMany(NodeWalker.Nodes).OfType<CharacteristicBound>().Any(x => x.Characteristics.Any(c => c is "Power" or "Toughness"));

    /// <summary>
    /// Whether a trick or a shield answers nothing: all the opponent's spells and abilities on the stack do to the player's creatures is take control of some, and it stops none of that. (With blocks declared there
    /// is a fight it may be for, and only the creature taken is no target for it.) Not what has a creature sacrificed or returned for it, which may be the one taken.
    /// </summary>
    public static bool NoAnswer(GameState state, PlayerId me, LegalAction action)
    {
        if (state.Step == Step.DeclareBlockers || !state.Stack.Any(x => x.Controller != me))
            return false;
        IReadOnlyList<IrNode> does;
        switch (action)
        {
            case CastSpell cast when Restraint.Arriving(state, action).Face is { IsInstant: true } face && (Restraint.OnlyForAFight(face) || Restraint.Shields(face)):
                does = face.Abilities;
                break;
            case ActivateAbility use when state.Object(use.Source) is { } source && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(use.Index) is ActivatedAbility ability && CardRoles.OfAbility(ability) == Role.Trick:
                does = [ability];
                break;
            default:
                return false;
        }
        var mine = state.Battlefield.Where(x => x.Controller == me && !x.PhasedOut).Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature).Select(x => x.Object).ToList();
        var taken = mine.Where(x => Taking(state, me, x) is not null).ToList();
        return taken.Count > 0 && taken.All(x => HelpsTheThief(state, me, x, does)) && !does.SelectMany(NodeWalker.Nodes).Any(x => x is Sacrifice or Draw or ChangeZone)
            && !Restraint.AnswersCasts(state, me)
            // (Nothing else there to answer: each of them takes.)
            && state.Stack.All(x => x.Controller == me || taken.Any(t => Taking(state, me, t)?.By.Id == x.Id));
    }

    /// <summary>Whether the player's own creature is about to be taken for more than the turn: given up for a cost, it costs nothing.</summary>
    public static bool Lost(GameState state, PlayerId me, GameObject creature) => state.Stack.Count > 0 && Taking(state, me, creature) is { ForGood: true };

    /// <summary>The player's creatures that the opponent is taking, or that go back to them at the end of the turn.</summary>
    public static List<GameObject> Going(GameState state, PlayerId me) =>
        [.. Borrowed(state, me), .. state.Stack.Any(x => x.Controller != me) ? state.Battlefield.Where(x => x.Controller == me && Taking(state, me, x) is not null) : []];

    /// <summary>The creatures the player controls for this turn only.</summary>
    public static List<GameObject> Borrowed(GameState state, PlayerId me) =>
        state.ControlEffectList.Any(x => x.Player == me && x.ExpiresAfterTurn is not null) ? [.. state.Battlefield.Where(x => Search.CombatPlans.Borrowed(state, me, x) && Characteristics.Of(state, x).IsCreature)] : [];

    /// <summary>Whether the action is an ability that has its player sacrifice a creature, and one of these may be it.</summary>
    public static bool Takes(GameState state, PlayerId me, LegalAction action, IReadOnlyList<GameObject> creatures) =>
        creatures.Count > 0 && action is ActivateAbility use && state.Object(use.Source) is { } source && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(use.Index) is ActivatedAbility ability
        && ability.Costs.OfType<ActionCost>().Select(x => x.Action).OfType<Sacrifice>().Select(x => x.Objects).OfType<ObjectSelector>()
            .Any(x => creatures.Any(c => !(x.Other && c.Id == source.Id) && (x.Filter is null || Filters.Matches(state, x.Filter with { Zone = null }, c, me, source.Id))));
}
