using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Choose target creature you don't control. Each creature you control that's a Wolf or a Werewolf deals damage equal to its power to
/// that creature" (Moonlight Hunt): the creature chosen. "That creature" had been taken for the ones that deal the damage, which
/// fought themselves. (What a creature deals to itself is said so, "to itself": Wisecrack.) "For each opponent, gain control of up to
/// one target creature that player controls until end of turn. Untap those creatures. They gain haste" (Molten Primordial): the
/// creatures gain it, and not the opponents.
/// </summary>
public static class WhoIsMeant
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        var said = abilities.SelectMany(NodeWalker.Nodes).ToList();
        if (!said.Any(x => x is DealDamage { Source: ObjectSelector { Binding: not null } } or Pump { Objects: Reference { Binding: not null } }))
            return abilities;
        var objects = said.OfType<ObjectSelector>().Where(x => x.Binding is not null).DistinctBy(x => x.Binding).ToList();
        bool Player(string binding) => objects.Any(x => x.Binding == binding && x.Filter?.Kinds is [{ Value: nameof(ObjectKind.Player) }]);
        string Before(string binding) => objects.TakeWhile(x => x.Binding != binding).LastOrDefault(x => x.Quantifier == Quantifier.Target && !Player(x.Binding))?.Binding;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            DealDamage { Source: ObjectSelector { Binding: { } dealer } } damage when Before(dealer) is { } hit && damage.Portions.Any(x => Dealt(x, dealer)) =>
                damage with { Portions = damage.Portions.Select(x => Dealt(x, dealer) ? x with { To = ((Reference)x.To) with { Binding = hit } } : x).ToList() },
            Pump { Objects: Reference { Binding: { } players, Text: "they" } they, Keywords.Count: > 0 } pump when Player(players) && Before(players) is { } taken =>
                pump with { Objects = they with { Binding = taken, Antecedent = null } },
            _ => node,
        })).ToList();
    }

    static bool Dealt(DamagePortion portion, string dealer) => portion.To is Reference { Text: "that creature" or "that permanent" or "that creature or planeswalker", Binding: { } to } && to == dealer;
}
