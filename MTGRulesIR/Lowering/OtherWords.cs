using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// The same sentence in an order the grammar reads: "it deals 5 damage instead if you control a wizard" is "if you control a wizard, it deals
/// 5 damage instead", and "if you would flip a coin, instead flip two" is "if you would flip a coin, flip two instead". For a line that isn't
/// read as it stands, and only where all of it is read then.
/// </summary>
public static class OtherWords
{
    // The start of a sentence: of the text, after the one before, or after an ability word, a cost or a bullet.
    const string Start = @"(?<=^|[.] |— |: |• |\) )";

    /// <summary>What to read in place of <paramref name="text"/>, the likeliest first.</summary>
    public static IEnumerable<string> Of(string text)
    {
        if (string.IsNullOrEmpty(text))
            yield break;
        var tried = new HashSet<string> { text };
        // "It also gets +1/+0", "also put a counter on it": besides what came before, which is said anyway. "Draw another card" is one more.
        var said = Regex.Replace(text, @"(?<!\bmay )\balso ", "", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\bdraw another card\b", "draw a card", RegexOptions.IgnoreCase);
        said = Regex.Replace(said, @"\b(discards?) another card\b", "$1 a card", RegexOptions.IgnoreCase);
        // "E instead if C" → "if C, E instead".
        said = Regex.Replace(said, Start + @"(?!if |as long as |when)([^.""()]+?) instead if ([^.""()]+)(?=[.])", "if $2, $1 instead", RegexOptions.IgnoreCase);
        // "If C, instead E" → "if C, E instead".
        said = Regex.Replace(said, Start + @"(if [^.""()]+?), instead ([^.""()]+)(?=[.])", "$1, $2 instead", RegexOptions.IgnoreCase);
        // "Equipped creature gets +1/+0, has '…,' and is a wizard in addition to its other types": three things said of it.
        if (Regex.Match(said, @"^((?:equipped|enchanted) creature) (gets [^,.""]+), (has ""[^""]+?)[,.]?"",? and ([^""]+)$", RegexOptions.IgnoreCase) is { Success: true } three)
            said = $"{three.Groups[1]} {three.Groups[2]}. {three.Groups[1]} {three.Groups[3]}.\" {three.Groups[1]} {three.Groups[4]}";
        if (tried.Add(said))
            yield return said;
        // "He's a spirit in addition to his other types": the card itself, as a player is always "they".
        var neutral = Regex.Replace(said, @"\b(?:he|she|him)\b", "it", RegexOptions.IgnoreCase);
        neutral = Regex.Replace(neutral, @"\b(?:his|her(?= \w))(?! (?:until|this|that|and|or|if|to|from|onto|into|in|on|under|with|at|for|unless|instead)\b)", "its", RegexOptions.IgnoreCase);
        neutral = Regex.Replace(neutral, @"\bher\b", "it", RegexOptions.IgnoreCase);
        if (tried.Add(neutral))
            yield return neutral;
        // "E if C" → "if C, E", unless C speaks of what E names.
        var first = Regex.Replace(said, Start + @"(?!if |as long as |when|activate|cast this|at the|you may cast)([^.""():]+?) if ((?![^.""()]*\b(?:it|its|it's|that|those|them|they|he|she|his|her|able)\b)[^.""():]+)(?=[.])", "if $2, $1", RegexOptions.IgnoreCase);
        if (tried.Add(first))
            yield return first;
    }
}
