using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Look at the top X cards of your library, where X is the number of Forests you control. You may reveal a creature card from among
/// them" (Nessian Game Warden), "sacrifice X Clues: target opponent reveals the top X cards of their library. You may put a nonland
/// permanent card … from among them onto the battlefield" (Lonis): "them" is the cards turned up, not the Forests counted or the Clues
/// paid. What is named after the cards are turned up, or by turning them up, stays what "them" is.
/// </summary>
public static class FromAmongThem
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        var nodes = abilities.SelectMany(NodeWalker.Nodes).ToList();
        var turned = nodes.FindIndex(TurnsUp);
        if (turned < 0)
            return abilities;
        // What says how many to turn up is written after the look, and is no more what was turned up than what stands before it.
        var how = nodes.OfType<LetVariable>().Where(x => NodeWalker.Nodes(x.Effect).Any(TurnsUp)).SelectMany(x => NodeWalker.Nodes(x.Definition)).ToHashSet<IrNode>(ReferenceEqualityComparer.Instance);
        var before = nodes.Take(turned).Concat(how).OfType<ObjectSelector>().Select(x => x.Binding)
            .Except(nodes.Skip(turned).Where(x => !how.Contains(x)).OfType<ObjectSelector>().Select(x => x.Binding)).Where(x => x is not null).ToHashSet();
        if (before.Count == 0)
            return abilities;
        // Only what is said once the cards are turned up: "exile one of them, then look …" keeps its own.
        var after = nodes.Skip(turned).ToHashSet(ReferenceEqualityComparer.Instance);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Related { Relation: Relation.Among, To: Reference { Binding: { } named, Text: "them" or "those cards" } it } among && before.Contains(named) && after.Contains(it)
                ? among with { To = new Reference(null, it.Text) } : node)).ToList();
    }

    /// <summary>Cards from the top of a library looked at, revealed, exiled or milled.</summary>
    static bool TurnsUp(IrNode node) => node switch
    {
        LookAt { What: ObjectSelector seen } => FromTheTop(seen),
        Reveal { What: ObjectSelector shown } => FromTheTop(shown),
        Exile { Objects: ObjectSelector exiled } => FromTheTop(exiled),
        Mill or RevealUntil => true,
        _ => false,
    };

    static bool FromTheTop(ObjectSelector cards) =>
        cards.Filter is { Zone.Zone: "Library", Qualifiers: { } qualifiers } && qualifiers.Any(x => x.Quality == "Top");
}
