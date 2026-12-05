using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// The grammar matches a number past twenty ("50", "100", "9999") as one token with no value, which lowers to the quantity
/// <c>Special("LargerNumber")</c>. When the line's text has exactly one such number, or exactly one past twenty, that is the value every one of them
/// meant ("pay 50 life: this artifact deals 50 damage to any target", "target creature gets -0/-9999 until end of turn").
/// </summary>
public static class LargerNumbers
{
    static readonly Regex _larger = new(@"(?<![0-9])[1-9][0-9]+(?![0-9])", RegexOptions.Compiled);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var numbers = _larger.Matches(text).Select(m => int.TryParse(m.Value, out var n) ? n : 0).Distinct().ToList();
        // Several numbers of two digits or more, one of them past twenty: the others have values of their own ("10+ | … deals 100 damage").
        if (numbers.Count > 1)
            numbers = numbers.Where(n => n > 20).ToList();
        if (numbers.Count != 1)
            return abilities;
        var value = new Fixed(numbers[0]);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Special { Kind: "LargerNumber" } ? value : node)).ToList();
    }
}
