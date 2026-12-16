using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// What a sensible player holds back from: a spell at a warded target whose ward it can't then pay (the spell is
/// countered and the mana wasted), and its last card when that's a land it has no use for yet (an empty hand tells the
/// opponent there's no trick; a card kept back might be one).
/// </summary>
public static class Restraint
{
    /// <summary>Whether an opponent's spell or ability on the stack targets <paramref name="target"/>.</summary>
    public static bool Threatened(GameState state, PlayerId me, TargetRef target) =>
        state.Stack.Any(x => x.Controller != me && x.Targets.Contains(target));

    /// <summary>The mana the player could make now: what's in its pool and one for each untapped permanent of its with a mana ability.</summary>
    public static int ManaAvailable(GameState state, PlayerId me) =>
        state.Player(me).Pool.Total
        + state.Battlefield.Count(x => x.Controller == me && !x.Tapped && (x.Card.IsLand || Characteristics.AbilitiesOf(state, x).Any(a => a is ActivatedAbility && MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => n is AddMana))));

    /// <summary>The mana a permanent's ward asks of a spell or ability that targets it; null without a ward paid in mana.</summary>
    public static int? WardCost(GameState state, GameObject obj)
    {
        int? most = null;
        foreach (var ability in Characteristics.AbilitiesOf(state, obj).OfType<TriggeredAbility>())
            if (ability is { Trigger: ObjectEvent { Events: var events }, Effect: UnlessPaid { Payment: PayCost { Cost: PayMana { Symbols: var symbols } } } } && events.Contains("BecomesTarget"))
                most = Math.Max(most ?? 0, ManaCost.Parse(string.Concat(symbols)).ManaValue);
        return most;
    }

    /// <summary>
    /// Whether targeting <paramref name="target"/> with <paramref name="source"/> (a spell being cast, or an ability of a
    /// permanent) would leave its ward unpaid: an opponent's warded permanent, with less mana left after the spell than
    /// the ward asks.
    /// </summary>
    public static bool WardUnaffordable(GameState state, PlayerId me, TargetRef target, ObjectId? source)
    {
        if (target.Object is not { } id || state.Object(id) is not { } obj || obj.Controller == me || WardCost(state, obj) is not { } ward)
            return false;
        var spell = source is { } s && state.Object(s) is { Zone: Zone.Hand or Zone.Stack or Zone.Graveyard or Zone.Exile } cast ? cast.Card.ManaCost.ManaValue : 0;
        return ManaAvailable(state, me) - spell < ward;
    }

    /// <summary>
    /// Whether to keep the land in hand rather than play it: it's the player's last card, and the mana it already has
    /// covers everything its permanents could spend mana on (their abilities, a locked door), so the land adds nothing
    /// this turn but an empty hand.
    /// </summary>
    public static bool HoldLastLand(GameState state, PlayerId me)
    {
        var hand = state.Player(me).Hand;
        if (hand.Count != 1 || state.Object(hand[0]) is not { Card.IsLand: true })
            return false;
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        return lands >= MostManaWanted(state, me);
    }

    /// <summary>The most mana any one thing the player's permanents can do costs: an activated ability's mana, a locked door's cost.</summary>
    static int MostManaWanted(GameState state, PlayerId me)
    {
        var most = 0;
        foreach (var obj in state.Battlefield.Where(x => x.Controller == me))
        {
            foreach (var ability in Characteristics.AbilitiesOf(state, obj).OfType<ActivatedAbility>())
            {
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Any(n => n is AddMana))
                    continue;
                var mana = ability.Costs.OfType<PayMana>().Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).ManaValue)
                    + (ability.Costs.Any(x => x is PayMana { Symbols: var symbols } && symbols.Any(y => y.Contains('X'))) ? 1 : 0);
                most = Math.Max(most, mana);
            }
            if (Game.LockedDoor(obj) is { } door)
                most = Math.Max(most, door.ManaCost.ManaValue);
        }
        return most;
    }
}
