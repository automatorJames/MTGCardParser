namespace MTGWorld.Server;

/// <summary>A card out of a pack: the set it is of, how rare it was there, and whether it shines.</summary>
public sealed record PackCard(string Name, string Set, int Rarity, bool Foil = false);

/// <summary>What a pack holds: so many commons, so many uncommons, so many rares, and of the uncommons each this likely to be a rare after all, as of the commons each this likely to be an uncommon.</summary>
public sealed record Recipe(int Commons, int Uncommons, int Rares, double Upgrade = 0, double Lift = 0)
{
    public int Count => Commons + Uncommons + Rares;

    /// <summary>How many cards of a rarity one may expect.</summary>
    public double Expect(int rarity) => rarity switch { 0 => Commons * (1 - Lift), 1 => Uncommons * (1 - Upgrade) + Commons * Lift, 2 => Rares + Uncommons * Upgrade, _ => 0 };
}

/// <summary>
/// Booster packs. Most sets came in fifteens, with a rare in each. The first small ones (Arabian Nights, Antiquities, The
/// Dark, Fallen Empires) came in eights and promised nothing: six from the sheet of commons and two from the other, on
/// which rares and uncommons were printed together, so that a pack has a rare in it about every other time, and now and
/// then two.
/// </summary>
public static class Pack
{
    public static readonly Recipe Usual = new(11, 3, 1);
    public static readonly Recipe Small = new(6, 2, 0, 0.3);

    /// <summary>What a shop sells loose out of a pack somebody has torn open: that somebody had the rare, and most of the uncommons.</summary>
    public static readonly Recipe Loose = new(3, 0, 0, Lift: 0.15);
    public static int LoosePrice(CardSet set, Market market) => (int)Math.Ceiling(Worth([(set, Loose)], market) * Share / 5) * 5;

    /// <summary>One card in so many shines. That began with Urza's Legacy; here every set always had a few.</summary>
    public const int Foils = 40;

    static readonly string[] Eights = ["arn", "atq", "drk", "fem"];
    public static bool IsSmall(string code) => Eights.Contains(code);
    public static bool IsSmall(CardSet set) => IsSmall(set.Code);
    public static Recipe RecipeOf(CardSet set) => IsSmall(set) ? Small : Usual;

    /// <summary>A pack of a set, the commons first and no card twice.</summary>
    public static IReadOnlyList<PackCard> Open(CardSet set, Random chance, Market market) => Open([(set, RecipeOf(set))], chance, market);

    /// <summary>A pack made up of more than one set, for a draft.</summary>
    public static IReadOnlyList<PackCard> Open(IEnumerable<(CardSet Set, Recipe Recipe)> parts, Random chance, Market market)
    {
        var cards = new List<PackCard>();
        foreach (var (set, recipe) in parts)
        {
            void Add(int rarity)
            {
                while (true)
                {
                    var name = set.Cards[rarity][chance.Next(set.Cards[rarity].Count)];
                    if (cards.Exists(x => x.Name == name) || Precious(market.Of(name)) && chance.Next(Market.Seldom) > 0)
                        continue;
                    cards.Add(new PackCard(name, set.Code, rarity, chance.Next(Foils) == 0));
                    return;
                }
            }
            for (var n = 0; n < recipe.Commons; n++)
                Add(recipe.Lift > 0 && chance.NextDouble() < recipe.Lift ? 1 : 0);
            for (var n = 0; n < recipe.Uncommons; n++)
                Add(chance.NextDouble() < recipe.Upgrade ? 2 : 1);
            for (var n = 0; n < recipe.Rares; n++)
                Add(2);
        }
        return [.. cards.OrderBy(x => x.Rarity)];
    }

    /// <summary>The dearest cards turn up as seldom in a pack as anywhere else (<see cref="Market.Precious"/>).</summary>
    static bool Precious(CardValue card) => card.Price >= Market.Precious;

    /// <summary>What the cards of a pack come to on the average, at the shops' prices; a foil is taken for a plain card.</summary>
    public static double Worth(CardSet set, Market market) => Worth([(set, RecipeOf(set))], market);

    public static double Worth(IEnumerable<(CardSet Set, Recipe Recipe)> parts, Market market) => parts.Sum(x => Enumerable.Range(0, 3).Sum(r =>
    {
        var cards = x.Set.Cards[r].Select(market.Of).Select(c => (c.Price, Weight: Precious(c) ? 1.0 / Market.Seldom : 1)).ToList();
        return x.Recipe.Expect(r) * cards.Sum(c => c.Price * c.Weight) / cards.Sum(c => c.Weight);
    }));

    /// <summary>
    /// What a shop asks for a pack, as a part of what its cards come to: less, so that packs are what duels are won for. But never as little as those cards
    /// bring when each of them is carried to the keeper who gives most for it (PackTests), or sold across one's own counter (OwnShopTests), or one could open packs for a living.
    /// </summary>
    public const double Share = 0.9;
    public static int Price(CardSet set, Market market) => (int)Math.Ceiling(Worth(set, market) * Share / 5) * 5;
}
