using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

/// <summary>
/// Each line of a spell names its targets anew ("#1", "#2"), so two lines may use one name for two targets: "Target creature gets +3/+0 until end of turn. /
/// Target creature gets +0/+3 until end of turn" (Martial Glory) had one target, not two (115.3). A line that takes a name an earlier one has for a
/// target gets names of its own.
/// </summary>
static class LineBindings
{
    public static CardRules Apart(CardRules rules)
    {
        var taken = new HashSet<string>();
        List<LineRules> lines = null;
        for (var i = 0; i < rules.Lines.Count; i++)
        {
            var line = rules.Lines[i];
            // (The modes of a modal spell are kept apart as they're folded: Modal.WithDistinctBindings.)
            if (line.Abilities is null || line.Text is null || line.Text.StartsWith('•') || line.Text.StartsWith('+'))
                continue;
            var named = line.Abilities.OfType<SpellAbility>().SelectMany(x => NodeWalker.Nodes(x)).Select(TargetName).Where(x => x is not null).ToHashSet();
            if (named.Overlaps(taken))
            {
                lines ??= [.. rules.Lines];
                var prefix = $"#line{i + 1}.";
                lines[i] = line with { Abilities = [.. line.Abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => Renamed(node, prefix)))] };
            }
            taken.UnionWith(named);
        }
        return lines is null ? rules : rules with { Lines = lines };
    }

    static string TargetName(IrNode node) => node switch
    {
        ObjectSelector { Quantifier: Quantifier.Target, Binding: { } name } => name,
        PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: { } name } => name,
        _ => null,
    };

    static IrNode Renamed(IrNode node, string prefix) => node switch
    {
        ObjectSelector { Binding: { } name } objects => objects with { Binding = prefix + name },
        PlayerSelector { Binding: { } name } player => player with { Binding = prefix + name },
        Reference { Binding: { } name } reference => reference with { Binding = prefix + name },
        _ => node,
    };
}
