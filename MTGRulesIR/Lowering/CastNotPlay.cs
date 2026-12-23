using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Until end of turn, you may cast that card" (Ragavan, Nimble Pilferer), "you may cast that card for as long as it remains exiled"
/// (Gonti, Lord of Luxury): cast, and a land is never cast, where one you "may play" is played. Asked of the whole line, so where it
/// speaks of playing as well it is left as it is.
/// </summary>
public static class CastNotPlay
{
    static readonly Regex _aside = new(@"\([^()]*\)");
    static readonly Regex _plays = new(@"\bplay(?:s|ed|ing)?\b", RegexOptions.IgnoreCase);
    static readonly Regex _casts = new(@"\bcast\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _aside.Replace(text, "") is var said && (_plays.IsMatch(said) || !_casts.IsMatch(said)))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is PlayCard { CastOnly: false, Card: not (null or Self) } play ? play with { CastOnly = true } : node)).ToList();
    }
}
