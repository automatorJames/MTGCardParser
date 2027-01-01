using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Survivors your opponents control can't block, and they can't attack you" (Varchild, Betrayer of Kjeldor): in a standing rule about a
/// group "they" are all that are in the group at any time, so the group is said again; nothing remembers whom a standing rule spoke of.
/// </summary>
public static class TheyOfAStatic
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => ability is StaticAbility { Effect: Sequence { Steps: [var first, ..] } said } ruling && GroupOf(first) is { Quantifier: Quantifier.All, Binding: { } named } group
            ? ruling with { Effect = said with { Steps = said.Steps.Select(x => Named(x, named, group)).ToList() } }
            : ability).ToList();

    static ObjectSelector GroupOf(Effect effect) =>
        effect switch
        {
            CombatRestriction restriction => restriction.Objects,
            Pump pump => pump.Objects,
            GrantAbility grant => grant.Objects,
            _ => null,
        } as ObjectSelector;

    static Effect Named(Effect step, string named, ObjectSelector group) =>
        step switch
        {
            CombatRestriction { Objects: Reference { Binding: var who } } restriction when who == named => restriction with { Objects = group },
            Pump { Objects: Reference { Binding: var who } } pump when who == named => pump with { Objects = group },
            GrantAbility { Objects: Reference { Binding: var who } } grant when who == named => grant with { Objects = group },
            _ => step,
        };
}
