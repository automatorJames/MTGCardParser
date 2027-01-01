using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Enchanted land has '{T}: Target creature gains flying until end of turn. Activate only as a sorcery.'": the limit
/// is the quoted ability's, but lowers as a limit of the line, after the ability that grants. Where the line's text has
/// the limit inside the quote, it is moved onto the grant (<see cref="GrantAbility.Limits"/>), so whatever is given the
/// ability is given its limit too.
/// </summary>
public static class QuotedLimits
{
    static readonly Regex _inside = new(@"activate (?:only|no more)[^"".]*\.\s*""|only you may activate this ability", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_inside.IsMatch(text))
            return abilities;
        for (var i = 0; i + 1 < abilities.Count; i++)
        {
            if (abilities[i + 1] is not ActivationLimits { ForCasting: false } limits)
                continue;
            var grants = NodeWalker.Nodes(abilities[i]).OfType<GrantAbility>().Where(x => x.Ability is ActivatedAbility).ToList();
            if (grants is not [{ Limits: null } grant])
                continue;
            var result = abilities.ToList();
            result[i] = (Ability)SelfReferenceRepair.Rewrite(abilities[i], node => ReferenceEquals(node, grant) ? grant with { Limits = limits } : node);
            result.RemoveAt(i + 1);
            return result;
        }
        return abilities;
    }
}
