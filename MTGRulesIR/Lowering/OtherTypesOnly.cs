using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Except it's a 1/1 white Spirit creature with flying in addition to its other types" (Kaya, Intangible Slayer): the types are added to those it
/// has, but the color said is its color (105.3), as opposed to "in addition to its other colors and types". The two had been read alike.
/// </summary>
public static class OtherTypesOnly
{
    static readonly Regex _types = new(@"\bin addition to (?:its|his|her|their) other (?:creature |land |card )?types\b", RegexOptions.IgnoreCase);
    static readonly Regex _colors = new(@"\bother colors\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_types.IsMatch(text) || _colors.IsMatch(text))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Animate { InAddition: true, Colors.Count: > 0, OnlyTheseColors: null } animate => animate with { OnlyTheseColors = true },
            BecomesAspect { InAddition: true, Negated: false, OnlyTheseColors: null } becomes when becomes.Aspects.Any(x => x.Vocabulary == "ManaColor") => becomes with { OnlyTheseColors = true },
            _ => node,
        })).ToList();
    }
}
