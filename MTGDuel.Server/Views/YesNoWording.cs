using System.Text.RegularExpressions;
using MTGEngine.Core;

namespace MTGDuel.Server.Views;

/// <summary>
/// A yes-or-no question as the screen asks it: the choice alone, and not the line of rules it comes from. The engine's own words stay as they are,
/// for logs and for the bots, some of which know a question by them. (Osseous Sticktwister quoted its whole ability, each turn.)
/// </summary>
public static partial class YesNoWording
{
    public static string Text(GameState state, YesNo asked) =>
        asked.Shown ?? Short(asked.Prompt, asked.Source is { } id && (state?.Object(id) ?? state?.LastKnownOf(id)) is { } source && !source.FaceDown ? source.Card.Name.Split(" // ")[0] : null);

    /// <param name="name">The card that asks, named where the words left out said which it is.</param>
    public static string Short(string prompt, string name = null)
    {
        // "You may: Whenever this creature attacks, you may exile …": the trigger has happened.
        if (May().Match(prompt) is { Success: true } may)
        {
            // (Of an ability in quotation marks, an emblem's, what the quote says.)
            var what = may.Groups["within"].Success ? may.Groups["what"].Value.Split('"')[0] : may.Groups["what"].Value;
            return $"{(name is null ? "" : name + ": ")}{(name is null ? "You" : "you")} may {Sentences(what).TrimEnd('.', '?')}?";
        }
        // "Pay {2} to prevent: at the beginning of your upkeep, … unless …": what paying is, then what happens without.
        if (Prevent().Match(prompt) is { Success: true } prevent && Otherwise(prevent.Groups["line"].Value) is { } otherwise)
            return $"{prevent.Groups["offer"].Value}? If you don't: {otherwise.Replace("{this}", name ?? "this", StringComparison.OrdinalIgnoreCase)}{(name is null || otherwise.Contains(name, StringComparison.OrdinalIgnoreCase) ? "" : $" ({name})")}.";
        return prompt;
    }

    /// <summary>What a line does "unless" something is paid, without when it does it; null when it doesn't read that way.</summary>
    static string Otherwise(string line)
    {
        var sentence = line.TrimEnd('?').Split(". ").FirstOrDefault(x => x.Contains(" unless ", StringComparison.OrdinalIgnoreCase));
        if (sentence is null)
            return null;
        sentence = Costs().Replace(sentence, "");
        // "Unless an opponent pays {2}, gain control of target artifact …" (Scarwood Bandits): what is done comes after.
        if (Regex.Match(sentence, "^unless [^,]*, (.+)$", RegexOptions.IgnoreCase) is { Success: true } after)
            return after.Groups[1].Value;
        var before = sentence[..sentence.IndexOf(" unless ", StringComparison.OrdinalIgnoreCase)];
        var said = (Trigger().Match(before) is { Success: true } trigger ? before[trigger.Length..] : before).Trim();
        said = said.StartsWith("then ", StringComparison.OrdinalIgnoreCase) ? said[5..] : said;
        return said.Length == 0 ? null : said;
    }

    // "draw a card. if you do, discard a card": each sentence begun as one.
    static string Sentences(string text) => Regex.Replace(text, @"(?<=[.!?]\s+)[a-z]", m => m.Value.ToUpperInvariant());

    // (The cost of an activated ability, the number rolled or the chapter is past as well, and "as this land enters".)
    [GeneratedRegex(@"^You may: (?:[^""]*(?<within>""))?(?:[^:"".]*:\s+|[\d—+]+ \| )?(?:[\w'’, ]+ — )?(?:(?:when|whenever|at|as)\b[^.:""]*?, |otherwise, )?(?:if [^.,]*, )?you may (?<what>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex May();
    [GeneratedRegex(@"^(?<offer>[^:]+) to prevent: (?<line>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Prevent();
    [GeneratedRegex(@"^(?:[\w'’ ]+ — )?(?:when|whenever|at)\b[^,]*, (?:if [^,]*, )?", RegexOptions.IgnoreCase)]
    private static partial Regex Trigger();
    // "{3}, {t}:", "[+3]:", "sacrifice this creature:", "I, ii —": what the ability cost, or the chapter it is, is past.
    [GeneratedRegex(@"^(?:[^:"".]*:\s+|[ivx, ]+ — )", RegexOptions.IgnoreCase)]
    private static partial Regex Costs();
}
