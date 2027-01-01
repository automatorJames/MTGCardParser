namespace MTGWorld.Server;

/// <summary>A card out of a pack: the set it is of, how rare it was there, and whether it is a foil.</summary>
public sealed record PackCard(string Name, string Set, int Rarity, bool Foil = false)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}

/// <summary>How many cards come from a set's sheet of commons, how many from that of uncommons and how many from that of rares; of the commons each this likely to be from that of uncommons after all; and whether basic lands may be among them.</summary>
public sealed record Recipe(int Commons, int Uncommons, int Rares, double Lift = 0, bool Lands = false)
{
    public int Count => Commons + Uncommons + Rares;

    /// <summary>How many cards of a sheet one may expect.</summary>
    public double Expect(int sheet) => sheet switch { 0 => Commons * (1 - Lift), 1 => Uncommons + Commons * Lift, 2 => Rares, _ => 0 };
}

/// <summary>
/// Booster packs, as they were (tools/world/sheets.py). Most sets came in fifteens, with a rare in each. The first small ones (Arabian
/// Nights, Antiquities, The Dark, Fallen Empires) and Homelands came in eights and promised nothing: six from the sheet of commons and two
/// from the other, on which rares and uncommons were printed together, the rares less often. Alliances came in twelves. On Alpha's sheets
/// there are basic lands, so that a third of a pack may be those; nobody gets anything for them, as they are free.
/// </summary>
public static class Pack
{
    /// <summary>What a shop sells loose out of a pack somebody has torn open: that somebody had the rare, and most of the uncommons.</summary>
    public static readonly Recipe Loose = new(3, 0, 0, Lift: 0.15);
    public static int LoosePrice(CardSet set, Market market) => (int)Math.Ceiling(Worth([(set, Loose)], market) * Share / 5) * 5;

    /// <summary>One card in so many is a foil, where there are any (<see cref="Condition.Foils"/>).</summary>
    public const int Foils = 40;

    static readonly string[] Eights = ["arn", "atq", "drk", "fem", "hml"];
    public static bool IsSmall(string code) => Eights.Contains(code);
    public static bool IsSmall(CardSet set) => IsSmall(set.Code);

    /// <summary>A pack of a set, the commons first and no card twice but basic lands.</summary>
    public static IReadOnlyList<PackCard> Open(CardSet set, Random chance)
    {
        if (set.Layouts is null)
            return Open(set, set.Booster, chance);
        var at = chance.Next(set.Layouts.Sum(x => x.Weight));
        var cards = new List<SheetCard>();
        foreach (var (sheet, count) in set.Layouts.First(x => (at -= x.Weight) < 0).Slots)
            for (var n = 0; n < count; n++)
                cards.Add(Draw(sheet, chance, x => Starters.IsFree(x.Name) || !cards.Exists(c => c.Name == x.Name)));
        return [.. cards.OrderBy(x => x.Rarity).Select(x => new PackCard(x.Name, set.Code, x.Rarity))];
    }

    /// <summary>A card of a sheet, each as likely as it often stands there, and again until it is one that will do; any, if none of them will.</summary>
    static SheetCard Draw(IReadOnlyList<SheetCard> sheet, Random chance, Func<SheetCard, bool> will)
    {
        var all = sheet.Sum(x => x.Copies);
        var any = !sheet.Any(will);
        while (true)
        {
            var at = chance.NextInt64(all);
            if (sheet.First(x => (at -= x.Copies) < 0) is var card && (any || will(card)))
                return card;
        }
    }

    /// <summary>So many cards from the sheets of a set.</summary>
    public static IReadOnlyList<PackCard> Open(CardSet set, Recipe recipe, Random chance)
    {
        var cards = new List<SheetCard>();
        void Add(int from)
        {
            var sheet = set.Sheets[from];
            var all = (int)sheet.Sum(x => x.Copies);
            while (true)
            {
                long at = chance.Next(all);
                var card = sheet.First(x => (at -= x.Copies) < 0);
                if (Starters.IsFree(card.Name) ? !recipe.Lands : cards.Exists(x => x.Name == card.Name))
                    continue;
                cards.Add(card);
                return;
            }
        }
        // The commons were cut so that there was something for every color among them.
        do
        {
            cards.Clear();
            for (var n = 0; n < recipe.Commons; n++)
                Add(recipe.Lift > 0 && chance.NextDouble() < recipe.Lift ? 1 : 0);
        }
        while (set.Balanced && recipe == set.Booster && cards.SelectMany(x => x.Colors).Distinct().Count() < 5);
        for (var n = 0; n < recipe.Uncommons; n++)
            Add(1);
        for (var n = 0; n < recipe.Rares; n++)
            Add(2);
        return [.. cards.OrderBy(x => x.Rarity).Select(x => new PackCard(x.Name, set.Code, x.Rarity, !Starters.IsFree(x.Name) && Condition.IsFoil(chance, 1.0 / Foils)))];
    }

    /// <summary>What the cards of a pack come to on the average, at the shops' prices; a foil is taken for a plain card.</summary>
    public static double Worth(CardSet set, Market market) => set.Layouts is not { } layouts ? Worth([(set, set.Booster)], market)
        : layouts.Sum(x => x.Weight * x.Slots.Sum(s => s.Count * s.Sheet.Sum(c => (double)c.Copies * (market.Of(c.Name)?.Price ?? 0)) / s.Sheet.Sum(c => (double)c.Copies))) / layouts.Sum(x => x.Weight);

    public static double Worth(IEnumerable<(CardSet Set, Recipe Recipe)> parts, Market market) => parts.Sum(x => Enumerable.Range(0, 3).Sum(from =>
    {
        var cards = x.Set.Sheets[from].Where(c => x.Recipe.Lands || !Starters.IsFree(c.Name)).ToList();
        return x.Recipe.Expect(from) is > 0 and var many ? many * cards.Sum(c => (double)c.Copies * (market.Of(c.Name)?.Price ?? 0)) / cards.Sum(c => c.Copies) : 0;
    }));

    /// <summary>
    /// What a shop asks for a pack, as a part of what its cards come to: less, so that packs are what duels are won for. But never as little as those cards
    /// bring when each of them is carried to the keeper who gives most for it (PackTests), or sold across one's own counter (OwnShopTests), or one could open packs for a living.
    /// </summary>
    public const double Share = 0.9;
    public static int Price(CardSet set, Market market) => (int)Math.Ceiling(Worth(set, market) * Share / 5) * 5;
}
