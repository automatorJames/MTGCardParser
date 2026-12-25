using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

public static partial class CombatPlans
{
    /// <summary>
    /// The opponent's blockers any one of which, once gone or tapped, leaves an attack that wins now, where it doesn't with all of them there: at 2 life
    /// behind a single flier the bot thought itself safe from a 2/3 flier, for the player of its rollouts spent its removal on the biggest creature, tapped or
    /// not, and never once killed it, where strong players did in 14 of 36.
    /// </summary>
    /// <param name="exact">By <see cref="WinningAttack"/>'s count of what gets past any blocks, for the attackers declared too.</param>
    public static IReadOnlyList<ObjectId> Openers(GameState state, PlayerId me, bool exact = false)
    {
        if (exact)
        {
            if (Attacking(state, me) is not { Count: > 0 } sent)
                return [];
            var all = Blockers(state, x => x != me);
            return all.Count == 0 || WinsThrough(state, me, sent, all) ? [] : [.. all.Select(x => x.Object.Id).Where(x => WinsThrough(state, me, sent, [.. all.Where(b => b.Object.Id != x)]))];
        }
        var life = state.OpponentsOf(me).Select(x => state.Player(x).Life).DefaultIfEmpty(0).Min();
        var able = state.Battlefield.Where(x => x.Controller == me).Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => CanAttack(state, x.Object, x.Traits)).ToList();
        // (Most turns end here.)
        if (able.Count == 0 || able.Sum(x => Dealt(x.Traits)) is var most && most < life && !able.Any(x => x.Traits.Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Any()))
            return [];
        var attackers = able.Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, x.Traits, chosen: false))).Where(x => Dealt(x.Traits) > 0).ToList();
        if (attackers.Sum(x => Dealt(x.Traits)) < life)
            return [];
        var blockers = Blockers(state, x => x != me);
        // (As SensibleAttack counts it: what can be blocked gets through past as many as there are blockers.)
        bool Wins(List<(GameObject Object, Characteristics Traits)> left)
        {
            var stoppable = attackers.Where(x => !TooFew(state, left, x)).Select(x => Dealt(x.Traits)).OrderByDescending(x => x).ToList();
            return attackers.Sum(x => Dealt(x.Traits)) - stoppable.Take(left.Count).Sum() >= life;
        }
        return Wins(blockers) ? [] : [.. blockers.Select(x => x.Object.Id).Where(x => Wins([.. blockers.Where(b => b.Object.Id != x)]))];
    }
}
