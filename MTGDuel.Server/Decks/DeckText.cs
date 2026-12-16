using System.Text.RegularExpressions;

namespace MTGDuel.Server.Decks;

/// <summary>A line of a pasted list that names no card the resolver knows, with the closest names it does.</summary>
public sealed record UnknownLine(int Line, string Text, string Name, int Count, bool Sideboard, IReadOnlyList<string> Suggestions);

/// <summary>A decklist read from text: what it names, where (main deck or sideboard), and the lines it couldn't read.</summary>
public sealed record ParsedDeckText(IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, IReadOnlyList<UnknownLine> Unknown, IReadOnlyList<string> Notes);

/// <summary>
/// Reads decklists however they were written: MTGO and Arena exports, forum posts, notes. Counts before or after the
/// name ("4 Bolt", "4x Bolt", "x4 Bolt", "Bolt x4", "Bolt (x4)", "Bolt *4", "4 - Bolt"), bullets and list numbering,
/// set and collector suffixes ("(M10) 146", "[M10]", "*F*"), section headers ("Deck", "Creatures (20)", "Sideboard",
/// "SB: 2 Bolt"), comments (#, //) and a sideboard after a blank line in a two-part list. Names are matched by the
/// resolver given (a card's canonical name, or null); a line whose every reading fails is kept as unknown, with the
/// suggestions the resolver offers.
/// </summary>
public static partial class DeckText
{
    // Section headers: a word or two, optionally with a count ("Creatures (20)", "Lands: 24", "Sideboard - 15").
    static readonly string[] MainHeaders = ["deck", "main", "maindeck", "main deck", "mainboard", "main board", "decklist", "deck list", "commander", "companion",
        "creatures", "creature", "spells", "spell", "instants", "instant", "sorceries", "sorcery", "artifacts", "artifact", "enchantments", "enchantment",
        "planeswalkers", "planeswalker", "lands", "land", "battles", "battle", "other", "other spells", "noncreature spells", "non-creature spells", "mana"];
    static readonly string[] SideHeaders = ["sideboard", "side board", "side", "sb", "sideboard cards", "maybeboard"];

    [GeneratedRegex(@"^\s*(?:[-*•·◦▪●○>+–—]+|\d+[.)](?=\s))\s*")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^(?<count>\d+)\s*[xX×]?\s*(?:[-–—:.)]\s*)?(?<name>.+)$")]
    private static partial Regex CountFirst();

    [GeneratedRegex(@"^[xX×]\s*(?<count>\d+)\s+(?<name>.+)$")]
    private static partial Regex TimesFirst();

    [GeneratedRegex(@"^(?<name>.+?)\s*(?:[-–—:,]\s*)?(?:\(\s*[xX×]?\s*(?<count>\d+)\s*[xX×]?\s*\)|\[\s*[xX×]?\s*(?<count>\d+)\s*\]|[xX×*]\s*(?<count>\d+)|(?<count>\d+)\s*[xX×])$")]
    private static partial Regex CountLast();

    [GeneratedRegex(@"^(?<name>.+?)\s+(?<count>\d+)$")]
    private static partial Regex BareCountLast();

    // "(M10) 146", "[M10]", "(m10)", "| M10 | 146", "*F*", "#146", "<foil>": printing details after a name.
    [GeneratedRegex(@"\s*(?:\*[A-Za-z]+\*|<[^>]*>|#\d+[a-z]?|\|\s*[A-Za-z0-9]{2,6}(?:\s*\|\s*[A-Za-z0-9-]+)?\s*\|?|\(\s*(?![xX×]?\d+\s*[xX×]?\s*\))[A-Za-z0-9]{2,6}\s*\)(?:\s*[A-Za-z0-9-]+)?|\[\s*(?![xX×]?\d+\s*\])[A-Za-z0-9]{2,6}(?::[A-Za-z0-9-]+)?\s*\](?:\s*[A-Za-z0-9-]+)?)\s*$")]
    private static partial Regex PrintingSuffix();

    // The set and collector number a printing suffix names: "(M10) 146", "[M10:146]", "| M10 | 146", "(M10)".
    [GeneratedRegex(@"(?:\((?<set>[A-Za-z0-9]{2,6})\)(?:\s*(?<number>[A-Za-z0-9-]+\*?))?|\[(?<set>[A-Za-z0-9]{2,6})(?::(?<number>[A-Za-z0-9-]+))?\](?:\s*(?<number>[A-Za-z0-9-]+))?|\|\s*(?<set>[A-Za-z0-9]{2,6})(?:\s*\|\s*(?<number>[A-Za-z0-9-]+))?\s*\|?)\s*$")]
    private static partial Regex PrintingParts();

    [GeneratedRegex(@"^(?:sb|sideboard)\s*[:\-–—]\s*", RegexOptions.IgnoreCase)]
    private static partial Regex SideboardPrefix();

    [GeneratedRegex(@"\s*[\(\[:\-–—]?\s*\d*\s*[\)\]]?\s*(cards?)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex HeaderCount();

    /// <param name="printing">
    /// The printing a line names, as a reference ("m10:146") the deck keeps for its art: given the card, the set code and
    /// the collector number (null when the line gives only a set), or null when the card has no such printing.
    /// </param>
    public static ParsedDeckText Parse(string text, Func<string, string> resolve, Func<string, IReadOnlyList<string>> suggest = null, bool blankLineStartsSideboard = true,
        Func<string, string, string, string> printing = null)
    {
        var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var read = new List<(int Line, string Text, string Name, int Count, bool Sideboard, bool Known, int Block, string Printing)>();
        var notes = new List<string>();
        var sideboard = false;
        var explicitSideboard = false;
        var block = 0;
        var blockHasCards = false;
        // Arena's "About" section ("Name My Deck") until the next header.
        var about = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim().Trim('﻿', '​');
            if (line.Length == 0)
            {
                if (blockHasCards)
                    (block, blockHasCards) = (block + 1, false);
                continue;
            }
            if (line.StartsWith('#') || line.StartsWith("//") || line.StartsWith("--"))
            {
                // "// Sideboard" is a header written as a comment.
                if (Header(line.TrimStart('#', '/', '-', ' ')) is { } commented)
                    SetSection(commented);
                continue;
            }
            if (Header(Bullet().Replace(line, "")) is { } early && resolve(line) is null)
            {
                SetSection(early);
                continue;
            }
            var lineSide = sideboard;
            if (SideboardPrefix().Match(line) is { Success: true } prefix)
            {
                line = line[prefix.Length..];
                lineSide = true;
                explicitSideboard = true;
            }
            line = Bullet().Replace(line, "");
            if (line.Length == 0)
                continue;
            if (line.Equals("about", StringComparison.OrdinalIgnoreCase))
            {
                about = true;
                continue;
            }
            if (Header(line) is { } header && resolve(line) is null)
            {
                about = false;
                SetSection(header);
                continue;
            }
            if (about)
                continue;
            if (Read(line, resolve) is { } found)
            {
                var named = printing is not null && PrintingParts().Match(line) is { Success: true } parts
                    ? printing(found.Name, parts.Groups["set"].Value.ToLowerInvariant(), parts.Groups["number"].Success ? parts.Groups["number"].Value.TrimEnd('*') : null)
                    : null;
                read.Add((i + 1, lines[i].Trim(), found.Name, found.Count, lineSide, true, block, named));
                blockHasCards = true;
                continue;
            }
            var guess = Readings(line, wholeLineFirst: false).First();
            read.Add((i + 1, lines[i].Trim(), guess.Name, guess.Count, lineSide, false, block, null));
            blockHasCards = true;
        }

        // MTGO's export: the main deck, a blank line, the sideboard, and no header. Taken so only when the list is in
        // exactly two parts and the second is a sideboard's size.
        if (blankLineStartsSideboard && !explicitSideboard && read.Count > 0 && read.Max(x => x.Block) == 1)
        {
            var second = read.Where(x => x.Block == 1).Sum(x => x.Count);
            var first = read.Where(x => x.Block == 0).Sum(x => x.Count);
            if (second <= 15 && first >= second)
            {
                for (var i = 0; i < read.Count; i++)
                    if (read[i].Block == 1)
                        read[i] = read[i] with { Sideboard = true };
                notes.Add($"The {second} cards after the blank line were taken as the sideboard.");
            }
        }

        var main = new List<DeckEntry>();
        var side = new List<DeckEntry>();
        foreach (var x in read.Where(x => x.Known))
        {
            var list = x.Sideboard ? side : main;
            var at = list.FindIndex(e => e.Name == x.Name);
            // Lines for one card merge; the first printing named is the one kept.
            if (at >= 0)
                list[at] = list[at] with { Count = list[at].Count + x.Count, Printing = list[at].Printing ?? x.Printing };
            else
                list.Add(new DeckEntry(x.Name, x.Count, x.Printing));
        }
        var unknown = read.Where(x => !x.Known).Select(x => new UnknownLine(x.Line, x.Text, x.Name, x.Count, x.Sideboard, suggest?.Invoke(x.Name) ?? [])).ToList();
        return new ParsedDeckText(main, side, unknown, notes);

        void SetSection(bool side)
        {
            about = false;
            sideboard = side;
            explicitSideboard |= side;
        }
    }

    /// <summary>Whether a line is a section header: true for the sideboard, false for a main-deck section, null when it isn't one.</summary>
    static bool? Header(string line)
    {
        var word = HeaderCount().Replace(line.Trim().TrimEnd(':'), "").Trim().TrimEnd(':').Trim().ToLowerInvariant();
        if (SideHeaders.Contains(word))
            return true;
        if (MainHeaders.Contains(word))
            return false;
        return null;
    }

    /// <summary>The first reading of a line whose name the resolver knows.</summary>
    static (string Name, int Count)? Read(string line, Func<string, string> resolve)
    {
        foreach (var (name, count) in Readings(line, wholeLineFirst: true))
            if (count > 0 && resolve(name) is { } known)
                return (known, count);
        return null;
    }

    /// <summary>The ways a line can be read, each with and without a printing suffix: counts before and after the name, then the line as a name alone. Matching tries the whole line first (a card called "1996 World Champion").</summary>
    static IEnumerable<(string Name, int Count)> Readings(string line, bool wholeLineFirst)
    {
        var seen = new HashSet<(string, int)>();
        if (wholeLineFirst && Clean(line) is { Length: > 0 } whole && seen.Add((whole, 1)))
            yield return (whole, 1);
        foreach (var candidate in Candidates(line))
        {
            var name = Clean(candidate.Name);
            if (name.Length > 0 && seen.Add((name, candidate.Count)))
                yield return (name, candidate.Count);
            var bare = Clean(PrintingSuffix().Replace(candidate.Name, ""));
            if (bare.Length > 0 && seen.Add((bare, candidate.Count)))
                yield return (bare, candidate.Count);
        }
    }

    static IEnumerable<(string Name, int Count)> Candidates(string line)
    {
        // Counts are tried on the line without its printing suffix too, so "4 Bolt (M10) 146" reads as 4 Bolts, not 146.
        var stripped = PrintingSuffix().Replace(line, "");
        foreach (var text in stripped == line ? [line] : new[] { line, stripped })
        {
            if (CountFirst().Match(text) is { Success: true } first)
                yield return (first.Groups["name"].Value, Count(first.Groups["count"].Value));
            if (TimesFirst().Match(text) is { Success: true } times)
                yield return (times.Groups["name"].Value, Count(times.Groups["count"].Value));
            if (CountLast().Match(text) is { Success: true } last)
                yield return (last.Groups["name"].Value, Count(last.Groups["count"].Value));
        }
        yield return (line, 1);
        yield return (stripped, 1);
        if (BareCountLast().Match(stripped) is { Success: true } bare)
            yield return (bare.Groups["name"].Value, Count(bare.Groups["count"].Value));
    }

    static int Count(string digits) => int.TryParse(digits, out var n) ? Math.Min(n, 999) : 0;

    static string Clean(string name) => name.Trim().Trim('"', '\'', '`', ',', ';', '.', ':', '-', '–', '—', '*', '_').Trim();
}
