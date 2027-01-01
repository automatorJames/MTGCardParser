namespace MTGEngine.Core;

/// <summary>
/// "Bolster 2. The chosen creature gains trample until end of turn. When that creature deals combat damage to a player this turn, convert
/// Optimus Prime": the creature with the least toughness that bolster chose, which the record leaves to "the chosen creature" and "that
/// creature" with nothing to say which. Both are tied to the one the keyword action notes here.
/// </summary>
static class TheOneBolstered
{
    public const string Binding = "#bolstered";

    public static IEnumerable<Ability> Named(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        var at = list.FindIndex(ability => MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Any(Bolsters));
        if (at < 0 || !MTGRulesIR.Lowering.NodeWalker.Nodes(list[at]).Any(x => x is Reference { Binding: null, Text: "the chosen creature" }))
            return list;
        return list.Select((ability, i) => i < at ? ability : (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
            node is Reference { Binding: null, Text: "the chosen creature" or "that creature" } it ? it with { Binding = Binding } : node));
    }

    /// <summary>Whether <paramref name="node"/> is the bolster that what is bound to <paramref name="binding"/> was chosen by.</summary>
    public static bool Names(IrNode node, string binding) => binding == Binding && Bolsters(node);

    static bool Bolsters(IrNode node) => node is KeywordAction { Actions: { } actions } && actions.Any(x => x.Keyword == "Bolster");
}
