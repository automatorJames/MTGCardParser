using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

/// <summary>
/// The attackers it costs nothing to send along: the mirror of <see cref="CombatPlans.Fed"/>. A Glimmer stayed home from an opponent whose only creature was
/// a 0/2, with nothing to block next turn, for the search had the two attacks level and took the smaller.
/// </summary>
public static class FreeAttackers
{
    /// <summary>
    /// Whether what <paramref name="more"/> has beyond <paramref name="attack"/> can only gain by going: each deals damage, no blockers could kill it, all of them together
    /// neither, it has no use untapped, and the opponent's next attack does no more for its being tapped.
    /// </summary>
    public static bool Along(GameState state, PlayerId me, IReadOnlyCollection<ObjectId> attack, ImmutableHashSet<ObjectId> more) =>
        more.Count > attack.Count && attack.All(more.Contains) && more.Except(attack).All(x => CantBeLost(state, x))
        && CombatPlans.SwingBack(state, me, more) <= CombatPlans.SwingBack(state, me, [.. attack]);

    static bool CantBeLost(GameState state, ObjectId id)
    {
        if (state.Object(id) is not { } attacker || Characteristics.Of(state, attacker) is not { IsCreature: true } traits || CombatPlans.Dealt(traits) <= 0
            || traits.Abilities.OfType<ActivatedAbility>().Any(a => a.Costs.Any(c => c is TapSelf)))
            return false;
        var blockers = state.Battlefield.Where(x => x.Controller != attacker.Controller).Select(x => (Object: x, Fight: CombatPlans.Foresee(state, attacker, x))).Where(x => x.Fight.Blocks).ToList();
        return !blockers.Any(x => x.Fight.AttackerDies)
            && (traits.HasKeyword("Indestructible") || blockers.Sum(x => CombatPlans.Dealt(Characteristics.Of(state, x.Object))) < Game.LethalThreshold(traits) - attacker.Damage);
    }
}
