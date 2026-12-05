using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "If it was kicked with its {r} kicker" lowers like "if it was kicked": the grammar's condition doesn't keep which of
/// the two kicker costs is meant. The line's text says, and the condition is given that cost ("Kicker:{r}"), one for each
/// such condition in the order the text names them.
/// </summary>
public static class WhichKicker
{
    /// <summary>What a cast is recorded with for one particular kicker cost paid, before the cost's symbols.</summary>
    public const string Prefix = "Kicker:";

    static readonly Regex _which = new(@"kicked with its ((?:\{[^}]+\})+) kicker", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _which.Matches(text) is not { Count: > 0 } matches)
            return abilities;
        var plain = 0;
        foreach (var ability in abilities)
            SelfReferenceRepair.Rewrite(ability, node =>
            {
                if (node is WasCastWith { How: "Kicked", Twice: false })
                    plain++;
                return node;
            });
        if (plain != matches.Count)
            return abilities;
        var at = 0;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is WasCastWith { How: "Kicked", Twice: false } kicked
                ? kicked with { How = Prefix + matches[at++].Groups[1].Value.ToLowerInvariant() }
                : node)).ToList();
    }
}
