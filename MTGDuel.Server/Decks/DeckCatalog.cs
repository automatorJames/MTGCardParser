using System.Globalization;
using System.Text;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGDuel.Server.Decks;

/// <summary>A card and how many of it.</summary>
public sealed record DeckEntry(string Name, int Count);

/// <summary>
/// A decklist as the duel uses it: its main deck and sideboard by name, and the cards in it the engine can't run (or
/// doesn't know). <see cref="Id"/> is "format/archetype/file" for a net deck, "pasted/…" for one pasted in.
/// </summary>
public sealed record DeckList(string Id, string Format, string Archetype, string Source, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, IReadOnlyList<string> Missing)
{
    public int MainCount => Main.Sum(x => x.Count);
    public bool Playable => Missing.Count == 0 && MainCount >= 40;
}

/// <summary>
/// The corpus's rules by card name and the net decks in the decks folder (the same files and the same runnable test as
/// ConsoleUtility's NetDecks, kept apart so the server doesn't depend on ConsoleUtility; fold them together once both
/// settle). A card is runnable when every line of every face is engine-closed and every IR node in it is supported.
/// </summary>
public sealed class DeckCatalog
{
    readonly Dictionary<string, (CardRules Rules, bool Runnable)> _known = new();
    readonly Dictionary<string, CardDefinition> _definitions = new();
    readonly Lock _lock = new();

    public IReadOnlyList<DeckList> NetDecks { get; }

    public DeckCatalog(string rulesPath, string decksFolder)
    {
        var vanilla = Path.Combine(decksFolder, "vanilla.jsonl");
        foreach (var line in File.ReadLines(rulesPath).Concat(File.Exists(vanilla) ? File.ReadLines(vanilla) : []))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var rules = IrJson.Deserialize<CardRules>(line);
            var runnable = rules.AllLines.All(x => x.EngineClosed && !x.Abilities.SelectMany(InterpreterSupport.Unsupported).Any());
            foreach (var key in Keys(rules.Name))
                _known.TryAdd(key, (rules, runnable));
        }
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

    public int CardCount => _known.Count;

    /// <summary>
    /// A decklist from text: "N Card Name" lines ("4x Name" and "Name" alone also work), a "Sideboard" line (or a blank
    /// line after the main deck has cards) before the sideboard; lines starting with # or // are comments.
    /// </summary>
    public DeckList Parse(string text, string id, string format = "pasted", string archetype = "Pasted deck", string source = null)
    {
        var main = new List<DeckEntry>();
        var side = new List<DeckEntry>();
        var missing = new List<string>();
        var inSideboard = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('#') || line.StartsWith("//"))
                continue;
            if (line.Length == 0)
            {
                inSideboard |= main.Count > 0 && format == "pasted";
                continue;
            }
            if (line.StartsWith("Sideboard", StringComparison.OrdinalIgnoreCase))
            {
                inSideboard = true;
                continue;
            }
            var count = 1;
            var name = line;
            var space = line.IndexOf(' ');
            if (space > 0 && int.TryParse(line[..space].TrimEnd('x', 'X'), out var n))
                (count, name) = (n, line[(space + 1)..].Trim());
            var canonical = _known.TryGetValue(Normalize(name), out var card) ? card.Rules.Name : name;
            if (card.Rules is null || !card.Runnable)
                missing.Add(canonical);
            var list = inSideboard ? side : main;
            var at = list.FindIndex(x => x.Name == canonical);
            if (at >= 0)
                list[at] = list[at] with { Count = list[at].Count + count };
            else
                list.Add(new DeckEntry(canonical, count));
        }
        // A card only in the sideboard keeps a deck playable, but can't be sided in.
        var mainMissing = missing.Where(x => main.Any(e => e.Name == x)).Distinct().ToList();
        return new DeckList(id, format, archetype, source, main, side, mainMissing);
    }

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
