using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Sorin deals 13 damage to any target" on Sorin the Mirthless, "if Kaito entered this turn" on Kaito Shizuki: a planeswalker's own first
/// name, standing alone, is that planeswalker, and not every permanent of the type of that name. "Each Garruk you control" and "a Lukka
/// planeswalker" are of the type, and say so.
/// </summary>
public static class OwnFirstName
{
    public static List<Ability> Restore(List<Ability> abilities, string card)
    {
        var first = card?.Split([' ', ','], 2)[0];
        if (string.IsNullOrEmpty(first))
            return abilities;

        HashSet<string> bound = [];
        bool Named(IrNode node) => node is ObjectSelector { Quantifier: Quantifier.All, Count: null, Other: false, Filter: { Kinds: [{ Vocabulary: nameof(G.PlaneswalkerType) } kind], Qualifiers: null, Controller: null, With: null, Zone: null } }
            && kind.Value == first;
        foreach (var own in abilities.SelectMany(NodeWalker.Nodes).Where(Named).Cast<ObjectSelector>())
            bound.Add(own.Binding ?? "");
        return bound.Count == 0 ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => Named(node) || node is Reference { Binding: { } to } && bound.Contains(to) ? new Self() : node)).ToList();
    }
}
