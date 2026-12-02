using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// The grammar matches a number past twenty ("50", "100", "9999") as one token with no value, which lowers to the quantity
/// <c>Special("LargerNumber")</c>. When the line's text has exactly one such number, that is the value every one of them
/// meant ("pay 50 life: this artifact deals 50 damage to any target", "target creature gets -0/-9999 until end of turn").
/// </summary>
public static class LargerNumbers
{
    static readonly Regex _larger = new(@"(?<![0-9])[1-9][0-9]+(?![0-9])", RegexOptions.Compiled);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var numbers = _larger.Matches(text).Select(m => int.Parse(m.Value)).Distinct().ToList();
        if (numbers.Count != 1)
            return abilities;
        var value = new Fixed(numbers[0]);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Special { Kind: "LargerNumber" } ? value : node)).ToList();
    }
}
