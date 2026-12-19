using Dapper;
using Microsoft.Data.SqlClient;
using MTGDuel.Server.Cards;

namespace MTGDuel.Server.Decks;

/// <summary>Where a library deck came from: the site, its page, its date, and for a tournament list the event and placing.</summary>
public sealed record DeckSource(string Site = null, string Url = null, string Date = null, string Event = null, string Placing = null, string Product = null);

/// <summary>
/// A deck in the library, as tools/decklib stores it: a saved deck's fields, plus where it came from, its commanders (a
/// Commander deck's, also counted in its main deck) and the names in its list the card pool doesn't have.
/// </summary>
public sealed record LibraryDeck(string Id, string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes, string Format,
    IReadOnlyList<string> Tags, DeckSource Source, IReadOnlyList<string> Commanders, IReadOnlyList<string> Unknown);

/// <summary>A library deck in a list: its id ("lib/&lt;source&gt;/&lt;id&gt;"), size, colors, tags and why it can't be played (nothing when it can).</summary>
public sealed record LibraryDeckSummary(string Id, string Name, int MainCount, int SideboardCount, IReadOnlyList<string> Colors, string Format, IReadOnlyList<string> Tags,
    IReadOnlyList<string> Problems, string Date);

/// <summary>
/// The deck library: decks gathered from the net (preconstructed products, tournament and community lists) and generated
/// for playtests, by tools/decklib, in the Magic database beside the card definitions (<see cref="LibraryDatabase"/>).
/// Read only here; read once and kept (there are thousands), again on <see cref="Reload"/>. A match plays one as
/// "lib/&lt;source&gt;/&lt;id&gt;"; as a debug match plays any deck, cards the engine can't run are left out of it there.
/// </summary>
public sealed class DeckLibrary(Func<IEnumerable<LibraryDeck>> load, CardPool pool)
{
    public const string Prefix = "lib/";

    readonly Lock _lock = new();
    Dictionary<string, (LibraryDeck Deck, LibraryDeckSummary Summary)> _decks;

    /// <summary>The library in the database at <paramref name="connectionString"/>.</summary>
    public static DeckLibrary FromDatabase(string connectionString, CardPool pool) => new(() => LibraryDatabase.Read(connectionString), pool);

    public void Reload()
    {
        lock (_lock)
            _decks = null;
    }

    Dictionary<string, (LibraryDeck Deck, LibraryDeckSummary Summary)> Decks()
    {
        lock (_lock)
        {
            if (_decks is not null)
                return _decks;
            var decks = new Dictionary<string, (LibraryDeck, LibraryDeckSummary)>(StringComparer.Ordinal);
            foreach (var read in load())
            {
                // The names the pool doesn't have, as it stands now.
                var deck = read with
                {
                    Sideboard = read.Sideboard ?? [], Tags = read.Tags ?? [], Commanders = read.Commanders ?? [],
                    Unknown = read.Main.Concat(read.Sideboard ?? []).Select(x => x.Name).Where(x => pool.Card(x) is null).Distinct().Order(StringComparer.Ordinal).ToList(),
                };
                decks[deck.Id] = (deck, Summary(deck));
            }
            return _decks = decks;
        }
    }

    LibraryDeckSummary Summary(LibraryDeck deck) =>
        new(deck.Id, deck.Name, deck.Main.Sum(x => x.Count), deck.Sideboard.Sum(x => x.Count),
            deck.Main.SelectMany(x => pool.Card(x.Name)?.Colors ?? []).Distinct().OrderBy(x => "WUBRG".IndexOf(x, StringComparison.Ordinal)).ToList(),
            deck.Format, deck.Tags, pool.Problems(deck.Main, deck.Sideboard), deck.Source?.Date);

    public LibraryDeck Get(string id) => Decks().TryGetValue(id.StartsWith(Prefix, StringComparison.Ordinal) ? id : Prefix + id, out var x) ? x.Deck : null;

    /// <summary>The decks with every tag in <paramref name="all"/> and, when <paramref name="any"/> names some, at least one of those; only playable ones when asked.</summary>
    public IReadOnlyList<LibraryDeckSummary> Find(IReadOnlyCollection<string> all, IReadOnlyCollection<string> any, bool playable) =>
        Decks().Values.Select(x => x.Summary)
            .Where(x => all.All(x.Tags.Contains) && (any.Count == 0 || any.Any(x.Tags.Contains)) && (!playable || x.Problems.Count == 0))
            .OrderBy(x => x.Id, StringComparer.Ordinal).ToList();

    /// <summary>How many decks have each tag.</summary>
    public IReadOnlyDictionary<string, int> TagCounts() =>
        Decks().Values.SelectMany(x => x.Deck.Tags).GroupBy(x => x).OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Count());

    /// <summary>A library deck as a match plays it, or null when there's none by that id.</summary>
    public DeckList AsDeckList(string id, DeckCatalog catalog)
    {
        if (Get(id) is not { } deck)
            return null;
        var missing = deck.Main.Where(x => catalog.Definition(x.Name) is null).Select(x => x.Name).ToList();
        missing.AddRange(pool.Problems(deck.Main, deck.Sideboard).Where(x => x.Contains("copies")));
        return new DeckList(deck.Id, deck.Format ?? "library", deck.Name, deck.Source?.Site ?? "the deck library", deck.Main, deck.Sideboard, missing, MinimumCards: 1);
    }
}

/// <summary>
/// The deck library's tables in the Magic database, as tools/decklib/common.py makes and fills them: Deck (one row a deck,
/// keyed by its source and its id there), DeckCard (its main deck and sideboard entries, in order, each by its CardId in
/// Card, or by the name the list wrote when no card has it) and DeckTag.
/// </summary>
public static class LibraryDatabase
{
    sealed record DeckRow(int DeckId, string Source, string ExternalId, string Name, string Format, string Notes,
        string Site, string Url, string SourceDate, string Event, string Placing, string Product);

    sealed record CardRow(int DeckId, byte Section, string Name, short Count, string Printing, bool IsCommander);

    sealed record TagRow(int DeckId, string Tag);

    /// <summary>Every deck, as "lib/&lt;source&gt;/&lt;id&gt;".</summary>
    public static IEnumerable<LibraryDeck> Read(string connectionString)
    {
        using var conn = new SqlConnection(connectionString);
        var rows = conn.Query<DeckRow>("select DeckId, Source, ExternalId, Name, Format, Notes, Site, Url, SourceDate, Event, Placing, Product from Deck").ToList();
        var cards = conn.Query<CardRow>("select dc.DeckId, dc.Section, coalesce(c.Name, dc.Name) Name, dc.Count, dc.Printing, dc.IsCommander " +
            "from DeckCard dc left join Card c on c.CardId = dc.CardId order by dc.DeckId, dc.Section, dc.Position", buffered: false).ToLookup(x => x.DeckId);
        var tags = conn.Query<TagRow>("select DeckId, Tag from DeckTag", buffered: false).ToLookup(x => x.DeckId, x => x.Tag);
        return rows.Select(row =>
        {
            var entries = cards[row.DeckId];
            IReadOnlyList<DeckEntry> Section(int section) => entries.Where(x => x.Section == section).Select(x => new DeckEntry(x.Name, x.Count, x.Printing)).ToList();
            return new LibraryDeck(DeckLibrary.Prefix + row.Source + "/" + row.ExternalId, row.Name, Section(0), Section(1), row.Notes ?? "", row.Format,
                tags[row.DeckId].Order(StringComparer.Ordinal).ToList(), new DeckSource(row.Site, row.Url, row.SourceDate, row.Event, row.Placing, row.Product),
                entries.Where(x => x.IsCommander).Select(x => x.Name).ToList(), []);
        }).ToList();
    }
}

/// <summary>
/// The tags that say what kind of deck a deck is, so a great many stay sortable. The kind: <c>custom</c> (built in the
/// deck builder), <c>netdeck</c> (a list imported from the net), <c>precon</c> (a product's deck as sold),
/// <c>tournament</c>, <c>community</c> (a player's published list), <c>playtest</c> (generated to put cards in play).
/// <c>bot-playtest</c>: a saved deck the agents' playtests draw from, kept out of the duel setup's lists unless asked for
/// (every other saved deck is the player's). The construction: <c>singleton</c>, <c>commander</c>, <c>brawl</c>, <c>half-deck</c>. And prefixed ones: <c>format:</c>,
/// <c>source:</c>, <c>product:</c>, <c>set:</c>, <c>year:</c>, <c>archetype:</c>.
/// </summary>
public static class DeckTags
{
    public const string BotPlaytest = "bot-playtest";

    /// <summary>A saved deck's tags when it has none recorded: an imported list's format makes it a net deck, for the bot playtests; anything else was built here.</summary>
    public static IReadOnlyList<string> Infer(string format) =>
        format is { Length: > 0 } ? ["netdeck", "format:" + format.ToLowerInvariant(), BotPlaytest] : ["custom"];

    /// <summary>Tags as given (trimmed, lower case, each once), or null when none are.</summary>
    public static IReadOnlyList<string> Clean(IReadOnlyList<string> tags) =>
        tags?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().ToLowerInvariant()).Distinct().Order(StringComparer.Ordinal).ToList() is { Count: > 0 } clean ? clean : null;
}
