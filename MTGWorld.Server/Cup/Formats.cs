using System.Collections.Concurrent;
using System.Text.Json;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// The rules of constructed tournaments while one set is the latest that is out (Cup/formats.json, whose head says how they were settled).
/// Without <see cref="Sets"/> every set that is out is allowed. <see cref="Word"/> is what a player reads of it.
/// </summary>
public sealed record Period(string Set, DateOnly AsOf, string Name, string Word, IReadOnlyList<string> Sets = null, IReadOnlyList<string> Banned = null, IReadOnlyList<string> Restricted = null, bool Legends = false);

/// <summary>
/// How a card stands: so many of it may be in a deck (null for any number), and if that is fewer than usual, why: "banned", "out" for one
/// whose sets are allowed no longer, "early" for one that isn't out yet, "restricted", or "legend" while there may be one of each.
/// </summary>
public sealed record Stands(int? Most, string Why);

/// <summary>What a deck may do in tournaments: nothing is wrong with one that has no <see cref="Troubles"/>, in a few words each; and the cards that are to blame, with why.</summary>
public sealed record DeckCheck(bool Legal, IReadOnlyList<string> Troubles, IReadOnlyDictionary<string, string> Cards);

/// <summary>A set that is allowed, as it is shown: one of the game's by its key, or a core set, which the game hasn't, by its name alone.</summary>
public sealed record AllowedSet(string Code, string Name, string Key);

/// <summary>What the page has to know of a period to mark any card and any deck by itself. The lists have only cards that could be played otherwise; those in Past are out, but none of their sets is allowed any longer.</summary>
public sealed record FormatView(int Released, string Name, string Word, IReadOnlyList<AllowedSet> Sets, IReadOnlyList<string> Legal, IReadOnlyList<string> Banned, IReadOnlyList<string> Restricted, IReadOnlyList<string> Legends, IReadOnlyList<string> Past);

/// <summary>
/// Which cards and decks are allowed in the shops' tournaments, by which set is the latest that is out. A card is if any printing of its name
/// is in an allowed set; and only cards that are out in this game and that the engine can run count.
/// </summary>
public sealed class Formats(Calendar calendar, CardPool pool)
{
    /// <summary>The fewest cards of a deck, and the most of a sideboard.</summary>
    public const int Least = 60, Side = 15;

    sealed record Book(Dictionary<string, string> Cores, Period[] Periods);

    static readonly Lazy<Book> _book = new(() =>
    {
        using var file = typeof(Formats).Assembly.GetManifestResourceStream("formats.json");
        return JsonSerializer.Deserialize<Book>(file, JsonSerializerOptions.Web);
    });

    /// <summary>One for each set of the calendar, in its order.</summary>
    public static IReadOnlyList<Period> Periods => _book.Value.Periods;
    public static Period At(int released) => Periods[Math.Clamp(released, 0, Periods.Count - 1)];

    readonly ConcurrentDictionary<int, Dictionary<string, Stands>> _cards = [];
    readonly ConcurrentDictionary<int, FormatView> _views = [];

    /// <summary>Whether a card's sets are allowed then, whatever the lists say of it.</summary>
    bool Allowed(string card, int released) => calendar.IsOut(card, released) && (At(released).Sets is not { } sets || pool.Card(card)?.Sets.Any(sets.Contains) == true);

    Dictionary<string, Stands> Cards(int released) => _cards.GetOrAdd(Math.Clamp(released, 0, Periods.Count - 1), n =>
    {
        var (now, usual) = (At(n), new Stands(CardPool.DefaultLimit, null));
        var (banned, restricted) = (now.Banned?.ToHashSet() ?? [], now.Restricted?.ToHashSet() ?? []);
        return calendar.CardsOut(n).ToDictionary(x => x, x =>
            !Allowed(x, n) ? new Stands(0, "out")
            : banned.Contains(x) ? new Stands(0, "banned")
            : restricted.Contains(x) ? new Stands(1, "restricted")
            : now.Legends && pool.Card(x).TypeLine.Contains("Legendary") ? new Stands(1, "legend")
            : pool.Limit(x) == CardPool.DefaultLimit ? usual : new Stands(pool.Limit(x), null));
    });

    /// <summary>Basic lands are always allowed, as many as one likes.</summary>
    public Stands Of(string card, int released) => Starters.IsFree(card) ? new(null, null) : Cards(released).GetValueOrDefault(card) ?? new(0, "early");
    public bool Legal(string card, int released) => Of(card, released).Most is not 0;

    /// <summary>What a tournament would say to a deck. <paramref name="fit"/> is how many of a card the player has by them and can shuffle, if that matters.</summary>
    public DeckCheck Check(IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side, int released, Func<string, int> fit = null)
    {
        var (cards, blame) = (main.Sum(x => x.Count), new Dictionary<string, string>());
        var (beside, not, over, lacks) = (side.Sum(x => x.Count), 0, 0, 0);
        foreach (var x in main.Concat(side).GroupBy(x => x.Name))
        {
            var (count, stands) = (x.Sum(e => e.Count), Of(x.Key, released));
            if (stands.Most is 0)
                (not, blame[x.Key]) = (not + 1, stands.Why);
            else if (count > stands.Most)
                (over, blame[x.Key]) = (over + 1, stands.Why ?? "many");
            else if (fit is not null && !Starters.IsFree(x.Key) && fit(x.Key) < count)
                (lacks, blame[x.Key]) = (lacks + 1, "lacks");
        }
        static string Cards(int n) => n == 1 ? "1 card" : $"{n} cards";
        List<string> troubles = [];
        if (cards < Least)
            troubles.Add($"{Cards(cards)}; needs {Least}");
        if (not > 0)
            troubles.Add($"{Cards(not)} not legal");
        if (over > 0)
            troubles.Add($"too many of {Cards(over)}");
        if (lacks > 0)
            troubles.Add($"{Cards(lacks)} missing or worn");
        if (beside > Side)
            troubles.Add($"{beside} in the sideboard; {Side} at most");
        return new(troubles.Count == 0, troubles, blame);
    }

    /// <summary>The sets that are allowed, a core set first.</summary>
    public IReadOnlyList<AllowedSet> Sets(int released) => At(released).Sets is not { } codes ? [.. calendar.Out(released).Select(x => new AllowedSet(x.Code, x.Name, x.Key))]
        : [.. codes.Select(x => calendar.Set(x) is { } set ? new AllowedSet(x, set.Name, set.Key) : new AllowedSet(x, _book.Value.Cores[x], null))];

    /// <summary>The first set whose coming out takes one of these cards out of the format, going by the sets and not by the lists, which nobody knows beforehand; or null if none does.</summary>
    public CardSet Until(IEnumerable<string> cards, int released)
    {
        var those = cards.Where(x => !Starters.IsFree(x)).Distinct().ToList();
        for (var n = released + 1; n < calendar.Sets.Count; n++)
            if (those.Exists(x => !Allowed(x, n)))
                return calendar.Sets[n];
        return null;
    }

    public FormatView View(int released) => _views.GetOrAdd(Math.Clamp(released, 0, Periods.Count - 1), n =>
    {
        IReadOnlyList<string> Those(string why) => [.. Cards(n).Where(x => x.Value.Why == why).Select(x => x.Key).Order(StringComparer.Ordinal)];
        return new(n, At(n).Name, At(n).Word, Sets(n), [.. Cards(n).Where(x => x.Value.Most is not 0).Select(x => x.Key).Order(StringComparer.Ordinal)], Those("banned"), Those("restricted"), Those("legend"), Those("out"));
    });

    /// <summary>What is otherwise than it was while another set was the latest: the one before, if it isn't said.</summary>
    public FormatChange Change(int released, int? since = null)
    {
        var then = since ?? released - 1;
        if (then < 0 || then >= released)
            return null;
        var (now, before) = (View(released), View(then));
        var left = before.Sets.Where(x => now.Sets.All(s => s.Code != x.Code)).ToList();
        IReadOnlyList<string> New(IReadOnlyList<string> a, IReadOnlyList<string> b) => [.. a.Except(b)];
        return new([.. now.Sets.Where(x => before.Sets.All(s => s.Code != x.Code))], left, New(now.Banned, before.Banned), New(now.Restricted, before.Restricted),
            [.. before.Legal.Except(now.Legal).Except(now.Banned)], [.. now.Legal.Except(before.Legal).Where(x => calendar.IsOut(x, then))]);
    }
}

/// <summary>What has changed: which sets came and left, which cards were banned and restricted, which can't be played any more as their sets have left, and which older ones can again.</summary>
public sealed record FormatChange(IReadOnlyList<AllowedSet> Came, IReadOnlyList<AllowedSet> Left, IReadOnlyList<string> Banned, IReadOnlyList<string> Restricted, IReadOnlyList<string> Gone, IReadOnlyList<string> Back);
