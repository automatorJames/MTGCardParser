using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>What a card is worth in the game (tools/world/card_values.py). Rarity: 0 common, 1 uncommon, 2 rare, 3 mythic.</summary>
public sealed record CardValue(string Name, int Rarity, decimal Strength, int Price, bool Joke);

/// <summary>A card, and how many of it.</summary>
public sealed record StockCard(string Name, int Count);

/// <summary>What a shop lays out: a card, how many of it, from which set and in what condition. The most a shop has of one kind are all alike.</summary>
public sealed record Ware(string Name, int Count, string Set, bool Foil = false, int Wear = 0)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}

/// <summary>
/// How well stocked a kind of shop is: how many different cards of each rarity it lays out, the most a card there may
/// cost, and of how many drawn at random the best is kept.
/// </summary>
public sealed record ShopGrade(string Name, int[] Shelves, int Dearest, int Picks, int Worth);

/// <summary>What shops lay out and what they pay. Chance comes from the caller, so that it can be settled in a test.</summary>
public sealed partial class Market
{
    /// <summary>Minutes until a shop has new cards: two of the game's days.</summary>
    public const int RestockMinutes = 20;

    /// <summary>
    /// The three kinds of shop: the one every town has, the better one further off, and the few whose doors are worth
    /// a journey. Those last show their case only to someone whose own cards come to <see cref="ShopGrade.Worth"/>.
    /// </summary>
    public static readonly ShopGrade[] Grades =
    [
        new("corner shop", [10, 4, 1, 0], 150, 1, 0),
        new("card shop", [9, 7, 3, 1], 600, 2, 0),
        new("collector's shop", [4, 8, 6, 3], int.MaxValue, 5, 2500),
    ];

    /// <summary>
    /// From this price on a card turns up only once in so many times that it might. The first set is small, and has the nine most
    /// powerful cards of all in it: else every tenth rare of the first days would be one, and worth more than all else.
    /// </summary>
    public const int Precious = 400;
    public const int Seldom = 6;

    readonly Lazy<Dictionary<string, CardValue>> _values;
    readonly ICalendar _calendar;
    readonly Func<string, PoolCard> _card;
    /// <summary>By which set is the latest out: the cards there are then, by rarity.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<int, CardValue[][]> _out = [];

    /// <param name="values">Every card the game can play that has a price, read when first asked for. Jokes, which no tournament allows, are known but never turn up by chance.</param>
    /// <param name="card">What a card is, by its name: a town goes by that in what it pays (<see cref="Here(Place, Copy)"/>). Without it all towns pay the same.</param>
    public Market(Func<IEnumerable<CardValue>> values, ICalendar calendar, Func<string, PoolCard> card = null)
    {
        _card = card ?? (_ => null);
        _values = new(() => values().ToDictionary(x => x.Name));
        _calendar = calendar;
    }

    public IReadOnlyCollection<CardValue> Values => _values.Value.Values;

    /// <summary>What a card is worth, or null if it isn't traded.</summary>
    public CardValue Of(string name) => _values.Value.GetValueOrDefault(name);

    /// <summary>What one copy is worth, which is what a shop asks for it: the card's price by the copy's condition. A fake is worth nothing.</summary>
    public int Worth(string name, int wear, bool foil, bool fake = false) =>
        fake || Of(name) is not { Price: > 0 } card ? 0 : Math.Max(2, (int)Math.Round(card.Price * Condition.Share(wear, foil, false, card.Price)));
    public int Worth(Copy x) => Worth(x.Name, x.Wear, x.Foil, x.Fake);
    /// <summary>What a copy would be worth if it is what it says it is, which is all its owner is told.</summary>
    public int Seems(Copy x) => Worth(x.Name, x.Wear, x.Foil);

    /// <summary>What a shop asks for a card, and what it gives for one: half, and never nothing.</summary>
    public static int Asks(CardValue card) => card.Price;
    public static int Gives(CardValue card) => Gives(card.Price);
    public static int Gives(int worth) => Math.Max(1, worth / 2);

    CardValue[][] Out(int released) => _out.GetOrAdd(Math.Min(released, _calendar.Sets.Count - 1), r =>
    {
        var there = Values.Where(x => x.Price > 0 && !x.Joke && !Starters.IsFree(x.Name) && _calendar.IsOut(x.Name, r)).OrderBy(x => x.Name, StringComparer.Ordinal).ToLookup(x => x.Rarity);
        return [.. Enumerable.Range(0, 4).Select(x => there[x].ToArray())];
    });

    /// <summary>
    /// One card of a rarity that is out, any of them as likely as any other but the precious ones. The first sets have few rares and no mythics: where there is
    /// none to be had it is one of the next rarity down, and null if there is nothing at all.
    /// </summary>
    public CardValue Draw(Random chance, int rarity, int released, Func<CardValue, bool> may = null)
    {
        for (; rarity >= 0; rarity--)
        {
            var cards = Out(released)[rarity];
            for (var tries = 0; tries < 30 && cards.Length > 0; tries++)
                if (cards[chance.Next(cards.Length)] is var card && (may is null || may(card)) && (card.Price < Precious || chance.Next(Seldom) == 0))
                    return card;
            if (cards.Where(x => may is null || may(x)).ToList() is { Count: > 0 } left)
                return left[chance.Next(left.Count)];
        }
        return null;
    }

    /// <summary>So many different cards of each rarity, of those that are out.</summary>
    public IReadOnlyList<string> Draw(Random chance, int[] perRarity, int released, int dearest = int.MaxValue)
    {
        var drawn = new HashSet<string>();
        for (var rarity = 0; rarity < perRarity.Length; rarity++)
            for (var n = 0; n < perRarity[rarity]; n++)
                if (Draw(chance, rarity, released, x => x.Price <= dearest && !drawn.Contains(x.Name)) is { } card)
                    drawn.Add(card.Name);
        return [.. drawn];
    }

    /// <summary>What a shop of a grade lays out: every rarity by its number of shelves, and of commons sometimes a few copies. Some had an owner before.</summary>
    public IReadOnlyList<Ware> Stock(Random chance, int grade, int released, Printings printings)
    {
        var g = Grades[grade];
        var stock = new Dictionary<string, Ware>();
        for (var rarity = 0; rarity < g.Shelves.Length; rarity++)
            for (var n = 0; n < g.Shelves[rarity]; n++)
            {
                var card = Enumerable.Range(0, g.Picks).Select(_ => Draw(chance, rarity, released, x => x.Price <= g.Dearest && !stock.ContainsKey(x.Name))).MaxBy(x => x?.Price ?? 0);
                if (card is null)
                    continue;
                var used = chance.NextDouble() < Condition.UsedChance;
                stock.Add(card.Name, new Ware(card.Name, rarity == 0 && !used ? chance.Next(1, 4) : 1, printings.Any(chance, card.Name, released), Condition.IsFoil(chance), used ? Condition.Worn(chance, "used") : 0));
            }
        return [.. stock.Values];
    }

    /// <summary>What a collection comes to at the shops' asking prices.</summary>
    public int Worth(IEnumerable<StockCard> cards) => cards.Sum(x => (Of(x.Name)?.Price ?? 0) * x.Count);
    public int Worth(IEnumerable<Copy> copies) => copies.Sum(Worth);

    /// <summary>
    /// What is in a chest, or in a courier's bag: a card of the rarity it was said to be, with coins to go with it.
    /// </summary>
    public (string Card, int Coins) Loot(Random chance, int rarity, int released) => (Draw(chance, rarity, released).Name, (rarity + 1) * chance.Next(10, 21));
}
