using System.Globalization;
using System.Text;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGDuel.Server.Decks;

/// <summary>A card and how many of it.</summary>
/// <param name="Printing">The printing whose art the deck shows, as "set:number" ("m10:146"); null for the card's default art.</param>
public sealed record DeckEntry(string Name, int Count, string Printing = null);

/// <summary>
/// A decklist as the duel uses it: its main deck and sideboard by name, and the cards in it the engine can't run (or
/// doesn't know). <see cref="Id"/> is "format/archetype/file" for a net deck, "pasted/…" for one pasted in.
/// </summary>
public sealed record DeckList(string Id, string Format, string Archetype, string Source, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, IReadOnlyList<string> Missing, int MinimumCards = 40)
{
    public int MainCount => Main.Sum(x => x.Count);
    public bool Playable => Missing.Count == 0 && MainCount >= MinimumCards;
}

/// <summary>
/// The corpus's rules by card name and the net decks in the decks folder (the same files and the same runnable test as
/// ConsoleUtility's NetDecks, kept apart so the server doesn't depend on ConsoleUtility; fold them together once both
/// settle). A card is runnable when every line of every face is engine-closed and every IR node in it is supported.
/// </summary>
public sealed class DeckCatalog
{
    readonly Dictionary<string, (CardRules Rules, bool Runnable)> _known = new();
    // The same cards by their names with everything but letters and digits dropped ("ach hans run" for "Ach! Hans, Run!").
    readonly Dictionary<string, string> _loose = new();
    List<(string Key, string Name)> _suggestable;
    readonly Dictionary<string, CardDefinition> _definitions = new();
    readonly Lock _lock = new();

    // What can be worn (gear.jsonl), by name: rules for one player that belong to a thing called after a card and say what it does for its
    // wearer. They aren't cards, and no deck can have them.
    readonly Dictionary<string, HouseRule> _worn = new();

    public IReadOnlyList<DeckList> NetDecks { get; private set; }

    public DeckCatalog(string rulesPath, string decksFolder)
    {
        var vanilla = Path.Combine(decksFolder, "vanilla.jsonl");
        // Each card is read and judged by itself, on all processors: one after the other they kept a server from answering for a quarter of
        // a minute. They are taken up in the file's order, as the first of a name counts.
        var cards = File.ReadLines(rulesPath).Concat(File.Exists(vanilla) ? File.ReadLines(vanilla) : []).Where(x => !string.IsNullOrWhiteSpace(x)).AsParallel().AsOrdered().Select(line =>
        {
            var rules = IrJson.Deserialize<CardRules>(line);
            // The engine's own judgment of a card it runs (the lowering report's executable count): it reads a line the way
            // the card definition will, so a sorcery's bare "manifest dread" counts as the keyword action it is.
            return (Rules: rules, Runnable: InterpretReport.BlockersOf(rules).Count == 0);
        });
        foreach (var (rules, runnable) in cards)
        {
            foreach (var key in Keys(rules.Name))
            {
                _known.TryAdd(key, (rules, runnable));
                _loose.TryAdd(Loose(key), rules.Name);
            }
        }
        if (Path.Combine(decksFolder, "gear.jsonl") is var gear && File.Exists(gear))
            foreach (var rules in File.ReadLines(gear).Where(x => !string.IsNullOrWhiteSpace(x)).Select(IrJson.Deserialize<CardRules>).Where(x => InterpretReport.BlockersOf(x).Count == 0))
                _worn[rules.Name] = new HouseRule(CardDefinition.From(rules), true, Play.SeatAhead.Said(rules));
        var decks = new List<DeckList>();
        if (Directory.Exists(decksFolder))
            foreach (var path in Directory.EnumerateFiles(decksFolder, "*.txt", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var parts = Path.GetRelativePath(decksFolder, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (parts.Length != 3)
                    continue;
                var text = File.ReadAllText(path);
                var archetype = text.Split('\n').FirstOrDefault()?.Trim().TrimStart('#', ' ') ?? parts[1];
                var source = text.Split('\n').Skip(1).FirstOrDefault()?.Trim().TrimStart('#', ' ');
                decks.Add(Parse(text, $"{parts[0]}/{parts[1]}/{Path.GetFileNameWithoutExtension(parts[2])}", parts[0], archetype, source));
            }
        NetDecks = decks;
    }

    /// <summary>
    /// Adds decks that come from no file, as a format of their own: played by id ("format/name"), and what a searching bot
    /// playing one of them takes its opponent to be playing one of.
    /// </summary>
    public void Add(string format, IEnumerable<(string Name, IReadOnlyList<DeckEntry> Main)> decks) =>
        NetDecks = [.. NetDecks, .. decks.Select(x => new DeckList($"{format}/{x.Name}", format, x.Name, null, x.Main, [], x.Main.Where(c => Definition(c.Name) is null).Select(c => c.Name).ToList()))];

    /// <summary>What a thing that is worn does for whoever wears it, or null if there is no such thing.</summary>
    public HouseRule Worn(string name) => _worn.GetValueOrDefault(name);

    public int CardCount => _known.Count;

    /// <summary>Every card the engine can run, by its canonical name.</summary>
    public IEnumerable<string> RunnableNames => _known.Values.Where(x => x.Runnable).Select(x => x.Rules.Name).Distinct();

    /// <summary>A name as written in a list ("lightning bolt", "Fire/Ice", "Jotun Grunt", "Ach Hans Run") as the corpus names it, or null.</summary>
    public string Resolve(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var key = Normalize(name);
        if (_known.TryGetValue(key, out var card))
            return card.Rules.Name;
        if (Loose(key) is { Length: > 0 } loose && _loose.TryGetValue(loose, out var named))
            return named;
        return null;
    }

    /// <summary>The corpus's runnable names closest to one it doesn't know: the same start, or a few letters off.</summary>
    public IReadOnlyList<string> Suggest(string name, int most = 3)
    {
        var loose = Loose(Normalize(name ?? ""));
        if (loose.Length < 3)
            return [];
        lock (_lock)
            _suggestable ??= _known.Values.Where(x => x.Runnable).Select(x => x.Rules.Name).Distinct().Select(x => (Loose(Normalize(x)), x)).ToList();
        var limit = Math.Max(2, loose.Length / 4);
        return _suggestable
            .Select(x => (x.Name, Distance: x.Key.StartsWith(loose, StringComparison.Ordinal) ? 0 : Levenshtein(loose, x.Key, limit)))
            .Where(x => x.Distance <= limit)
            .OrderBy(x => x.Distance).ThenBy(x => x.Name.Length).ThenBy(x => x.Name, StringComparer.Ordinal)
            .Take(most).Select(x => x.Name).ToList();
    }

    static string Loose(string normalized) => new(normalized.Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Edit distance, given up past <paramref name="limit"/> (returns limit + 1).</summary>
    static int Levenshtein(string a, string b, int limit)
    {
        if (Math.Abs(a.Length - b.Length) > limit)
            return limit + 1;
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var best = current[0];
            for (var j = 1; j <= b.Length; j++)
            {
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                best = Math.Min(best, current[j]);
            }
            if (best > limit)
                return limit + 1;
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    /// <summary>
    /// A decklist from text, read however it's written (<see cref="DeckText"/>): a card the corpus doesn't have, or
    /// the engine can't run, is listed as missing. A net deck file's blank lines don't start its sideboard (its
    /// "Sideboard" line does); a pasted list's may.
    /// </summary>
    public DeckList Parse(string text, string id, string format = "pasted", string archetype = "Pasted deck", string source = null, int minimumCards = 40)
    {
        var parsed = Read(text, blankLineStartsSideboard: format == "pasted");
        var missing = parsed.Unknown.Where(x => !x.Sideboard).Select(x => x.Name)
            .Concat(parsed.Main.Where(x => Definition(x.Name) is null).Select(x => x.Name)).Distinct().ToList();
        var main = parsed.Main.Concat(parsed.Unknown.Where(x => !x.Sideboard).Select(x => new DeckEntry(x.Name, x.Count))).ToList();
        var side = parsed.Sideboard.Concat(parsed.Unknown.Where(x => x.Sideboard).Select(x => new DeckEntry(x.Name, x.Count))).ToList();
        // A card only in the sideboard keeps a deck playable, but can't be sided in.
        return new DeckList(id, format, archetype, source, main, side, missing, minimumCards);
    }

    /// <summary>A pasted list read against the corpus: cards resolve by any name they're listed under (loosely), the rest come back with suggestions.</summary>
    /// <param name="printing">Finds the printing a line names ("(M10) 146"): card, set code, collector number or null.</param>
    public ParsedDeckText Read(string text, bool blankLineStartsSideboard = true, Func<string, string, string, string> printing = null) =>
        DeckText.Parse(text, Resolve, name => Suggest(name), blankLineStartsSideboard, printing);

    /// <summary>A card's lowered rules (its text and the IR the engine runs), by any name it's listed under, and whether the engine can run it; null when it isn't in the corpus.</summary>
    public (CardRules Rules, bool Runnable)? Rules(string name) => _known.TryGetValue(Normalize(name), out var card) ? card : null;

    /// <summary>The engine's definition of a card, by any name it's listed under; null when it isn't in the corpus or can't run.</summary>
    public CardDefinition Definition(string name)
    {
        if (!_known.TryGetValue(Normalize(name), out var card) || !card.Runnable)
            return null;
        lock (_lock)
        {
            if (!_definitions.TryGetValue(card.Rules.Name, out var definition))
                _definitions[card.Rules.Name] = definition = CardDefinition.From(card.Rules);
            return definition;
        }
    }

    /// <summary>The cards of a list, expanded, in list order (the order the game's shuffle starts from).</summary>
    public ImmutableList<CardDefinition> Cards(IEnumerable<DeckEntry> entries) =>
        entries.SelectMany(x => Enumerable.Repeat(Definition(x.Name) ?? throw new InvalidOperationException($"{x.Name} can't be played"), x.Count)).ToImmutableList();

    /// <summary>The names a card is listed by: its full name ("Fire // Ice" also as "Fire/Ice") and its front face's.</summary>
    static IEnumerable<string> Keys(string name)
    {
        yield return Normalize(name);
        if (name.Contains(" // "))
            yield return Normalize(name[..name.IndexOf(" // ", StringComparison.Ordinal)]);
    }

    public static string Normalize(string name)
    {
        var plain = new StringBuilder();
        foreach (var c in name.Replace(" // ", "/").Replace('’', '\'').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                plain.Append(char.ToLowerInvariant(c));
        return plain.ToString().Trim();
    }
}
