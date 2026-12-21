using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>A tournament decklist from <c>decks/</c>: its format, archetype and main deck, and the cards in it the engine can't run yet.</summary>
sealed record NetDeck(string Format, string Archetype, string Id, Deck Deck, IReadOnlyList<string> Missing)
{
    public bool Playable => Missing.Count == 0 && Deck.Cards.Count >= 40;
    public string Name => $"{Format}/{Archetype}/{Id}";
}

/// <summary>
/// Reads the decklists fetched by <c>tools/fetch-decks.py</c> (<c>decks/&lt;format&gt;/&lt;archetype&gt;/&lt;id&gt;.txt</c>: comment
/// lines, then "N Card Name" lines, then "Sideboard" and the sideboard, which is left out) and resolves each card by name
/// against the corpus's rules. A card is runnable when every line of it is engine-closed and supported, the same test
/// as <see cref="CorpusDecks"/>; a deck is playable when every card is.
/// </summary>
static class NetDecks
{
    public static IReadOnlyList<NetDeck> Load(string rulesPath, string folder)
    {
        var known = new Dictionary<string, (CardRules Rules, bool Runnable)>();
        // Cards with no rules text aren't in the corpus; vanilla.jsonl beside the decks has them (the vanilla command).
        var vanilla = Path.Combine(folder, "vanilla.jsonl");
        foreach (var line in File.ReadLines(rulesPath).Concat(File.Exists(vanilla) ? File.ReadLines(vanilla) : []))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var rules = IrJson.Deserialize<CardRules>(line);
            var runnable = rules.AllLines.All(x => x.EngineClosed && !x.Abilities.SelectMany(InterpreterSupport.Unsupported).Any());
            foreach (var key in Keys(rules.Name))
                known.TryAdd(key, (rules, runnable));
        }
        var definitions = new Dictionary<string, CardDefinition>();
        var decks = new List<NetDeck>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.txt", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var parts = Path.GetRelativePath(folder, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (parts.Length != 3)
                continue;
            var cards = new List<CardDefinition>();
            var missing = new List<string>();
            foreach (var raw in File.ReadLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("Sideboard", StringComparison.OrdinalIgnoreCase))
                    break;
                var space = line.IndexOf(' ');
                if (line.StartsWith('#') || space < 1 || !int.TryParse(line[..space], out var count))
                    continue;
                var name = line[(space + 1)..].Trim();
                if (!known.TryGetValue(Normalize(name), out var card) || !card.Runnable)
                {
                    missing.Add(name);
                    continue;
                }
                if (!definitions.TryGetValue(card.Rules.Name, out var definition))
                    definitions[card.Rules.Name] = definition = CardDefinition.From(card.Rules);
                cards.AddRange(Enumerable.Repeat(definition, count));
            }
            var archetype = File.ReadLines(path).FirstOrDefault()?.TrimStart('#', ' ') ?? parts[1];
            decks.Add(new NetDeck(parts[0], archetype, Path.GetFileNameWithoutExtension(parts[2]), new Deck(archetype, cards.ToImmutableList()), missing));
        }
        return decks;
    }

    /// <summary>The names a card is listed by: its full name ("Fire // Ice" also as "Fire/Ice") and its front face's.</summary>
    static IEnumerable<string> Keys(string name)
    {
        yield return Normalize(name);
        if (name.Contains(" // "))
            yield return Normalize(name[..name.IndexOf(" // ", StringComparison.Ordinal)]);
    }

    static string Normalize(string name)
    {
        var plain = new StringBuilder();
        foreach (var c in name.Replace(" // ", "/").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                plain.Append(char.ToLowerInvariant(c));
        return plain.ToString().Trim();
    }

    /// <summary><c>deckcheck rules.jsonl decks</c>: which decks the engine can play, by format and archetype, and the cards that keep the most decks out.</summary>
    public static void Check(string rulesPath, string folder)
    {
        var decks = Load(rulesPath, folder);
        foreach (var format in decks.GroupBy(x => x.Format))
        {
            Console.WriteLine($"{format.Key}: {format.Count(x => x.Playable)} of {format.Count()} decks playable");
            foreach (var archetype in format.GroupBy(x => x.Archetype))
            {
                var missing = archetype.SelectMany(x => x.Missing).Distinct().ToList();
                Console.WriteLine($"  {archetype.Key,-30} {archetype.Count(x => x.Playable)}/{archetype.Count()}   {(missing.Count == 0 ? "" : "missing: " + string.Join(", ", missing.Take(8)) + (missing.Count > 8 ? $", … ({missing.Count})" : ""))}");
            }
        }
        Console.WriteLine("Cards keeping the most decks out (decks missing only this card, then decks missing it at all):");
        var ranked = decks.SelectMany(x => x.Missing.Distinct().Select(card => (Card: card, Alone: x.Missing.Distinct().Count() == 1)))
            .GroupBy(x => x.Card)
            .Select(x => (Card: x.Key, Alone: x.Count(y => y.Alone), All: x.Count()))
            .OrderByDescending(x => x.Alone).ThenByDescending(x => x.All).Take(40);
        foreach (var (card, alone, all) in ranked)
            Console.WriteLine($"  {card,-32} {alone,3} {all,4}");
    }
}

/// <summary>
/// <c>vanilla out.jsonl</c>: the card database's cards with no rules text (vanilla creatures such as Grizzly Bears and
/// Savannah Lions), as rules records with no lines. The corpus leaves them out, as it lowers only text, but decks play them.
/// </summary>
static class VanillaCards
{
    public static void Write(Glyphotype.GlobalSettings settings, string path)
    {
        using var conn = new Microsoft.Data.SqlClient.SqlConnection(MTGGlyphs.Data.CardDatabaseSettings.Current.ConnectionString);
        var cards = Dapper.SqlMapper.Query<MTGGlyphs.Data.Card>(conn, "select * from Card where InCorpus = 1 and Text is null and Types is not null and Name not like '% // %'").ToList();
        var lines = cards.GroupBy(x => x.Name).Select(x => x.First()).OrderBy(x => x.Name, StringComparer.Ordinal).Select(card =>
            IrJson.Serialize(new CardRules(card.Name, card.Types, [], new CardInfo(
                card.ManaCost, card.Supertypes, card.Subtypes, card.Power, card.Toughness, card.Loyalty,
                string.IsNullOrEmpty(card.Keywords) ? null : card.Keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                string.IsNullOrEmpty(card.Colors) ? null : card.Colors))));
        File.WriteAllLines(path, lines);
        Console.WriteLine($"{cards.Count:N0} cards with no rules text written to {path}");
    }
}
