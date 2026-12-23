using System.Text.RegularExpressions;
using MTGGlyphs.Data;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A card called by its own name in its text: the corpus puts "{this}" for the whole name only, where Oracle text says "Ajani" for Ajani,
/// Strength of the Pride, "Bilbo" for Bilbo, Birthday Celebrant, and a double-faced card's one face by that face's name. A line that isn't
/// read as it stands is read again with "{this}" for those.
/// </summary>
public static class OwnName
{
    // Not where the word is a kind of thing or another card's name: "another rhino", "a card named …".
    const string NotAKind = @"(?<![\w'-])(?<!\b(?:an?|another|other|each|all|target|named|non) )";

    /// <summary><paramref name="text"/> with "{this}" for the card's own name; null when it isn't named there.</summary>
    public static string AsThis(string cardName, string supertypes, string text)
    {
        if (string.IsNullOrEmpty(cardName) || string.IsNullOrEmpty(text))
            return null;
        var said = NamesOf(cardName, supertypes?.Contains("Legendary", StringComparison.OrdinalIgnoreCase) == true).OrderByDescending(x => x.Length)
            .Aggregate(text, (left, name) => Regex.Replace(left, NotAKind + Regex.Escape(name) + @"(?![\w-])", "{this}", RegexOptions.IgnoreCase));
        return said == text ? null : said;
    }

    public static string AsThis(Card card, string text) => AsThis(card?.Name, card?.Supertypes, text);

    static IEnumerable<string> NamesOf(string cardName, bool legendary)
    {
        foreach (var face in cardName.Split(" // ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return face;
            if (face.IndexOf(", ", StringComparison.Ordinal) is > 0 and var comma)
                yield return face[..comma];
            // "Hazduhr" for Hazduhr the Abbot, "Hivis" for Hivis of the Scale: a legend's, as other names open with common words.
            else if (legendary && Regex.Match(face, @"^(?!the )(\S+(?: \S+)?) (?:of|the|from) ", RegexOptions.IgnoreCase) is { Success: true } first)
                yield return first.Groups[1].Value;
        }
    }
}
