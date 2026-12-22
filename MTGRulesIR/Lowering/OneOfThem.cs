using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Look at the top five cards of your library. Exile one of them face down and put the rest on the bottom of your library in a
/// random order. … If you don't, put that card into your hand" (Discover the Impossible), "exile one of them face down, then put the
/// rest into their graveyard. You may cast that card …" (Thief of Sanity): "that card" is the one picked out, not the rest, which
/// were moved after it.
/// </summary>
public static class OneOfThem
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        var nodes = abilities.SelectMany(NodeWalker.Nodes).ToList();
        var at = nodes.FindIndex(x => Picked(x) is { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 }, Binding: null, Filter.With: { } with } && with.Any(p => p is Related { Relation: Relation.Among }));
        if (at < 0)
            return abilities;
        var rest = nodes.FindIndex(at, x => x is ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Rest } });
        if (rest < 0)
            return abilities;
        // "Put a creature card from among them onto the battlefield …. Return that creature to its owner's hand" (Arthur, Marigold Knight).
        var creature = nodes[at] is ChangeZone;
        // (How long it "remains exiled" is told by the permission itself.)
        var lasting = nodes.OfType<Remains>().Select(x => (IrNode)x.Objects).ToHashSet(ReferenceEqualityComparer.Instance);
        var later = nodes.Skip(rest + 1).Where(x => creature ? x is Reference { Binding: null, Text: "that creature" } : x is ObjectSelector { Quantifier: Quantifier.Those, Binding: null, Count: null,
            Filter: null or { Kinds: null or [{ Value: nameof(ObjectKind.Card) or nameof(ObjectKind.Spell) }], Qualifiers: null, With: null, Zone: null, Controller: null } } && !lasting.Contains(x)).ToHashSet(ReferenceEqualityComparer.Instance);
        if (later.Count == 0)
            return abilities;
        var picked = Picked(nodes[at]);
        var used = nodes.OfType<ObjectSelector>().Select(x => x.Binding).Concat(nodes.OfType<PlayerSelector>().Select(x => x.Binding)).ToHashSet();
        var name = Enumerable.Range(1, 99).Select(x => $"#{x}").First(x => !used.Contains(x));
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Exile exile && ReferenceEquals(exile.Objects, picked) ? exile with { Objects = picked with { Binding = name } }
            : node is ChangeZone put && ReferenceEquals(put.Objects, picked) ? put with { Objects = picked with { Binding = name } }
            : later.Contains(node) ? new Reference(name, creature ? "that creature" : "that card") : node)).ToList();
    }

    static ObjectSelector Picked(IrNode node) => node switch
    {
        Exile exile => exile.Objects as ObjectSelector,
        ChangeZone { To.Zone: "Battlefield" } put => put.Objects as ObjectSelector,
        _ => null,
    };
}
