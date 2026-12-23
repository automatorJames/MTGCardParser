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
        // "Enchanted permanent is a colorless food artifact with … and loses all other card types and abilities": it loses its abilities
        // before it has the new ones, and what it becomes takes the place of its other types.
        said = Regex.Replace(said, Start + @"(enchanted \w+|target \w+|it)(?: is|'s| becomes?) (an? (?:[^.,""]+ )?(?:artifact|land)(?: with [^.""]+?)?),? and (?:it )?loses all other (card types|card types and abilities|abilities)(?=[.])", m =>
        {
            var (it, becomes, loses) = (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value);
            var again = it.StartsWith("target", StringComparison.OrdinalIgnoreCase) ? "it" : it;
            return loses == "card types" ? $"{it} becomes {becomes}" : $"{it} loses all other abilities. {again} becomes {becomes}";
        }, RegexOptions.IgnoreCase);
        if (tried.Add(said))
            yield return said;
        // "Prevent all combat damage target creature would deal this turn": the damage that would be dealt by it.
        said = Regex.Replace(said, @"\b(prevent (?:all|the next \w+) (?:combat |noncombat )?damage) (?:that )?((?!would be\b)[^.,""]+?) would deal( to [^.,""]+?)?( this turn)?(?=[.,""]|$)",
            m => $"{m.Groups[1]} that would be dealt{m.Groups[3]}{m.Groups[4]} by {m.Groups[2]}", RegexOptions.IgnoreCase);
        // "He's a spirit in addition to his other types": the card itself, as a player is always "they".
        var neutral = Regex.Replace(said, @"\b(?:he|she|him)\b", "it", RegexOptions.IgnoreCase);
        neutral = Regex.Replace(neutral, @"\b(?:his|her(?= \w))(?! (?:until|this|that|and|or|if|to|from|onto|into|in|on|under|with|at|for|unless|instead)\b)", "its", RegexOptions.IgnoreCase);
        neutral = Regex.Replace(neutral, @"\bher\b", "it", RegexOptions.IgnoreCase);
        if (tried.Add(neutral))
            yield return neutral;
        // "As long as …, it's a 0/0 creature and it has flying": "it is a 0/0 creature and has flying", two things said of it.
        var spelled = Regex.Replace(neutral, @"\bit's (?=an? )", "it is ", RegexOptions.IgnoreCase);
        spelled = Regex.Replace(spelled, @"\bthey're (?=[\w/]+ )", "they are ", RegexOptions.IgnoreCase);
        spelled = Regex.Replace(spelled, @"(\bit is an? [^.""]+?) and it (?=has |can't |gets )", "$1 and ", RegexOptions.IgnoreCase);
        if (tried.Add(spelled))
            yield return spelled;
        // "E if C" → "if C, E", unless C speaks of what E names.
        var first = Regex.Replace(said, Start + @"(?!if |as long as |when|activate|cast this|at the|you may cast)([^.""():]+?) if ((?![^.""()]*\b(?:it|its|it's|that|those|them|they|he|she|his|her|able)\b)[^.""():]+)(?=[.])", "if $2, $1", RegexOptions.IgnoreCase);
        if (tried.Add(first))
            yield return first;
        var plainer = Plainer(said);
        if (tried.Add(plainer))
            yield return plainer;
        // And in the wordings that more than one card shares and the grammar reads otherwise said (SaidOtherwise).
        foreach (var from in new[] { plainer, neutral })
            if (SaidOtherwise.Of(from) is var otherwise && tried.Add(otherwise))
                yield return otherwise;
    }

    const string Keyword = @"(?:flying|first strike|double strike|deathtouch|haste|hexproof|indestructible|lifelink|menace|reach|trample|vigilance)";

    /// <summary>What is said in a roundabout way, said the way most cards do.</summary>
    static string Plainer(string said)
    {
        string Say(string what, string with) => Regex.Replace(said, what, with, RegexOptions.IgnoreCase);
        // "Put a charm counter on this artifact or remove one from it".
        said = Say(@"\b(put an? (\S+) counter on [^.,""]+? or remove )one (?=from\b)", "$1a $2 counter ");
        // "Choose first strike, vigilance, or lifelink. creatures you control gain that ability": gain your choice of them.
        said = Say(Start + $@"choose ({Keyword}(?:, {Keyword})*,? or {Keyword})\. ([^.""]+?) (gains?) (?:that|the chosen) ability\b", "$2 $3 your choice of $1");
        // "Create your choice of a food token or a treasure token".
        said = Say(@"\bcreate your choice of (?=an? )", "create ");
        // "Put a flying, lifelink, or +1/+1 counter on it".
        said = Say(@"\bput an? ((?:[\w+/ ]+, )+or [\w+/]+) counter on\b", "put your choice of a $1 counter on");
        // "Return all creature cards that were put into your graveyard from the battlefield this turn".
        said = Say(@"\b(all|each|any number of) ([^.,""]*?\bcards?) (?:that were |that was )?put into your graveyard from the battlefield this turn", "$1 $2 in your graveyard that were put there from the battlefield this turn");
        // "Cast any number of cards exiled with this creature without paying their mana costs".
        said = Say(@"(?<!you may )\bcast any number of cards exiled with ([^.""]+?) without paying", "you may cast any number of spells from among cards exiled with $1 without paying");
        // "Target land without a blaze counter on it".
        said = Say(@"\b(?:without|that doesn't have) an? (\S+) counter on (it|them)\b", "with no $1 counters on $2");
        said = Say(@"\bthe player whose turn it is\b(?![^()]*\))", "the active player");
        // What stands in parentheses only explains, whatever the grammar knows of it - but for the mana ability of a basic land type's card, which is all its line says.
        if (Regex.Replace(said, @"\s*\([^()]*\)", "") is { } bare && bare.Any(char.IsLetter))
            said = bare;
        return said;
    }
}
