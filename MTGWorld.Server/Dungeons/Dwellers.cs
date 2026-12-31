using System.Text.Json;
using System.Text.RegularExpressions;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// Whoever lives in a dungeon, a castle or a keep has had time to work on their deck. It is still the deck of that creature, but its weakest cards have given way to
/// the best that others of its colors play by then: every card is out of a deck written for this game (<see cref="Rivals"/>, <see cref="Bosses"/>), so that it can be played, and by somebody who doesn't think far ahead.
/// On the roads they play what they always did.
/// </summary>
public sealed partial class Dwellers(CardPool pool, CardCatalog catalog, DeckCatalog decks, Market market, ICalendar calendar)
{
    /// <summary>
    /// So many cards of the forty are better than outside, the more the deeper it is. In the hands of the scales' simple bots (tools/world/scales --castle) a starter deck then gets through the nearest
    /// castle once in more than a hundred tries, where it was six, and a deck of somebody with fifty wins four times. In a keep there are three times as many duels to one life, so there it is only a little, and whoever has a key is hard enough as they are.
    /// </summary>
    public static int Swaps(DungeonDoor at, bool turnkey = false) => at.Keep ? turnkey ? 0 : 2 : 4 + 2 * at.Depth;

    /// <summary>By how much a card has to be better than what it takes the place of, as a drafter judges them (<see cref="Ratings"/>).</summary>
    const double Better = 0.8;
    /// <summary>Of the best there are, not everybody has the same: a card may seem so much better or worse to one of them than it is.</summary>
    const double Taste = 0.9;
    /// <summary>How many creatures there should be at least, and how many cards that cost five or more at most.</summary>
    const int Creatures = 14, Heavy = 6;
    /// <summary>What costs so much is seldom played in a duel as short as these.</summary>
    const int Dearest = 7;

    readonly Ratings _ratings = new(pool, catalog, decks, market);
    readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int, int), Rival> _known = [];
    readonly System.Collections.Concurrent.ConcurrentDictionary<int, IReadOnlyList<DraftCard>> _shelf = [];

    /// <summary>A creature's deck in there with so many sets out, or null if there is nobody of that name.</summary>
    public Rival At(DungeonDoor at, string name, int released, bool turnkey = false) => At(name, released, Swaps(at, turnkey));
    public Rival At(string name, int released, int swaps) => _known.GetOrAdd((name, Math.Min(released, calendar.Sets.Count - 1), swaps), x => Rivals.At(x.Item1, x.Item2) is { } rival ? Sharpen(rival, x.Item2, x.Item3) : null);

    /// <summary>What asks something of its owner turn by turn, or hurts them too: that is for somebody who has built a deck for it.</summary>
    [GeneratedRegex(@"at the beginning of your upkeep, (sacrifice|unless|you may pay|pay|~ deals|you lose)|cumulative upkeep|damage[^.]* each player|as an additional cost|half your|that's dealt to its owner|~'s owner loses|when you control no|~ is dealt damage, sacrifice", RegexOptions.IgnoreCase)]
    private static partial Regex Trouble();
    bool Troubles(string name) => catalog.Lookup([name]).TryGetValue(name, out var entry) && entry.GetProperty("faces")[0].TryGetProperty("oracleText", out var text) && text.ValueKind == JsonValueKind.String
        && Trouble().IsMatch(Itself().Replace(text.GetString().Replace(name, "~"), "~"));
    [GeneratedRegex(@"\bthis (creature|enchantment|artifact)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Itself();

    /// <summary>What there is to choose from: the good cards of everybody's decks that are out, but none beyond price, which could be won.</summary>
    IReadOnlyList<DraftCard> Shelf(int released) => _shelf.GetOrAdd(released, r =>
        [.. Rivals.All.SelectMany(x => x.Deck).Concat(Learned.All.Values.SelectMany(x => x.Deck.Deck)).Concat(Bosses.All.SelectMany(x => x.Decks).SelectMany(x => new Rival("", "", x.Deck).Deck))
            .Select(x => x.Name).Distinct().Where(x => !Starters.IsFree(x) && calendar.IsOut(x, r) && market.Of(x) is { Price: < Market.Precious, Joke: false } && !Troubles(x))
            .Select(_ratings.Of).Where(x => !x.Land && x.Score >= 5 && x.Cost < Dearest).OrderBy(x => x.Name, StringComparer.Ordinal)]);

    Rival Sharpen(Rival rival, int released, int swaps)
    {
        var deck = rival.Deck.ToDictionary(x => x.Name, x => x.Count);
        var cards = deck.Keys.Where(x => !Starters.IsFree(x)).Select(_ratings.Of).ToDictionary(x => x.Name);
        var spells = cards.Values.Where(x => !x.Land).ToList();
        var colors = spells.SelectMany(x => x.Colors).ToHashSet();
        // A second color that is only dabbled in brings nothing of which two are needed.
        var much = colors.ToDictionary(x => x, x => spells.Where(c => c.Colors.Contains(x)).Sum(c => deck[c.Name]));
        // The same for one of them every time, and another for the next.
        double Liked(DraftCard x) => x.Score + Taste * (2 * new Random(Hash(rival.Name + x.Name)).NextDouble() - 1);
        var shelf = Shelf(released).Where(x => x.Colors.All(colors.Contains) && (x.Colors.Length > 0 || x.Creature || colors.Count == 0) && x.Pips.All(p => p.Value < 2 || much.GetValueOrDefault(p.Key) >= 8)).OrderByDescending(Liked).ToList();
        int Count(Func<DraftCard, bool> what) => cards.Values.Where(what).Sum(x => deck.GetValueOrDefault(x.Name));
        for (var n = 0; n < swaps; n++)
        {
            var (creatures, heavy, burns) = (Count(x => x.Creature), Count(x => x.Cost >= 5), Balance.Burns(deck.Select(x => new DeckEntry(x.Key, x.Value))));
            var done = false;
            // The weakest first; whoever's deck it is stays as many as they are.
            foreach (var old in cards.Values.Where(x => !x.Land && x.Name != rival.Name && deck.GetValueOrDefault(x.Name) > 0).OrderBy(x => x.Score).ThenBy(x => x.Name, StringComparer.Ordinal).ToList())
            {
                var next = shelf.FirstOrDefault(x => x.Score >= old.Score + Better && deck.GetValueOrDefault(x.Name) < (x.Cost >= 5 ? 2 : 3) && (!old.Creature || x.Creature || creatures > Creatures) && (x.Creature || creatures >= Creatures)
                    && heavy - (old.Cost >= 5 ? 1 : 0) + (x.Cost >= 5 ? 1 : 0) <= Math.Max(Heavy, heavy) && burns + Balance.QuickBurn.GetValueOrDefault(x.Name) <= Balance.MostQuickBurn);
                if (next is null)
                    continue;
                cards[next.Name] = next;
                deck[old.Name]--;
                deck[next.Name] = deck.GetValueOrDefault(next.Name) + 1;
                done = true;
                break;
            }
            if (!done)
                break;
        }
        return new Rival(rival.Name, rival.DeckName, string.Join("; ", deck.Where(x => x.Value > 0).Select(x => $"{x.Value} {x.Key}")));
    }

    /// <summary>A number of a text that is the same in every run.</summary>
    static int Hash(string text) => text.Aggregate(17, (a, x) => unchecked(a * 31 + x)) & int.MaxValue;
}
