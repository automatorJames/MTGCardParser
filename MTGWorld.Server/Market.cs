namespace MTGWorld.Server;

/// <summary>What a card is worth in the game (tools/world/card_values.py). Rarity: 0 common, 1 uncommon, 2 rare, 3 mythic.</summary>
public sealed record CardValue(string Name, int Rarity, decimal Strength, int Price, bool Joke);

/// <summary>A card on a shop's shelf, and how many of it.</summary>
public sealed record StockCard(string Name, int Count);

/// <summary>
/// How well stocked a kind of shop is: how many different cards of each rarity it lays out, the most a card there may
/// cost, and of how many drawn at random the best is kept.
/// </summary>
public sealed record ShopGrade(string Name, int[] Shelves, int Dearest, int Picks, int Worth);

/// <summary>What shops lay out and what they pay. Chance comes from the caller, so that it can be settled in a test.</summary>
public sealed class Market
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
        new("collector's shop", [4, 8, 6, 3], int.MaxValue, 5, 1500),
    ];

    readonly Dictionary<string, CardValue> _values;
    readonly CardValue[][] _byRarity;

    /// <param name="values">Every card the game can play that has a price. Jokes, which no tournament allows, are known but never turn up by chance.</param>
    public Market(IEnumerable<CardValue> values)
    {
        _values = values.ToDictionary(x => x.Name);
        _byRarity = [.. Enumerable.Range(0, 4).Select(r => _values.Values.Where(x => x.Rarity == r && x.Price > 0 && !x.Joke).OrderBy(x => x.Name, StringComparer.Ordinal).ToArray())];
    }

    public IReadOnlyCollection<CardValue> Values => _values.Values;

    /// <summary>What a card is worth, or null if it isn't traded.</summary>
    public CardValue Of(string name) => _values.GetValueOrDefault(name);

    /// <summary>What a shop asks for a card, and what it gives for one: half, and never nothing.</summary>
    public static int Asks(CardValue card) => card.Price;
    public static int Gives(CardValue card) => Math.Max(1, card.Price / 2);

    /// <summary>One card of a rarity, any of them as likely as any other.</summary>
    public CardValue Draw(Random chance, int rarity) => _byRarity[rarity][chance.Next(_byRarity[rarity].Length)];

    /// <summary>So many different cards of each rarity.</summary>
    public IReadOnlyList<string> Draw(Random chance, int[] perRarity)
    {
        var drawn = new HashSet<string>();
        for (var rarity = 0; rarity < perRarity.Length; rarity++)
            for (var n = 0; n < perRarity[rarity];)
                if (drawn.Add(Draw(chance, rarity).Name))
                    n++;
        return [.. drawn];
    }

    /// <summary>What a shop of a grade lays out: every rarity by its number of shelves, and of commons sometimes a few copies.</summary>
    public IReadOnlyList<StockCard> Stock(Random chance, int grade)
    {
        var g = Grades[grade];
        var stock = new Dictionary<string, StockCard>();
        for (var rarity = 0; rarity < g.Shelves.Length; rarity++)
            for (var n = 0; n < g.Shelves[rarity];)
            {
                var card = Enumerable.Range(0, g.Picks).Select(_ => Affordable(chance, rarity, g.Dearest)).MaxBy(x => x.Price);
                if (stock.TryAdd(card.Name, new StockCard(card.Name, rarity == 0 ? chance.Next(1, 4) : 1)))
                    n++;
            }
        return [.. stock.Values];
    }

    CardValue Affordable(Random chance, int rarity, int dearest)
    {
        while (true)
            if (Draw(chance, rarity) is { } card && card.Price <= dearest)
                return card;
    }

    /// <summary>What a collection comes to at the shops' asking prices.</summary>
    public int Worth(IEnumerable<StockCard> cards) => cards.Sum(x => (Of(x.Name)?.Price ?? 0) * x.Count);

    /// <summary>
    /// What is in a chest, or in a courier's bag: a card of the rarity it was said to be, with coins to go with it.
    /// </summary>
    public (string Card, int Coins) Loot(Random chance, int rarity) => (Draw(chance, rarity).Name, (rarity + 1) * chance.Next(10, 21));
}
