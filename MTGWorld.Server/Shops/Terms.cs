using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A kind of card a keeper is after: how they say it, and which cards those are.</summary>
public sealed record Taste(string Words, Func<PoolCard, bool> Likes);

/// <summary>
/// How a town's store deals: how much more or less than the usual price it asks, and what its keeper pays well for. Each
/// town has its own, for good, by the player's world and the town's number.
/// </summary>
public sealed record Terms(int Land, int Percent, Taste Taste)
{
    /// <summary>The least and the most a store asks, in hundredths of what a card is worth.</summary>
    public const int Least = 90, Most = 120;

    /// <summary>
    /// What a store gives, in hundredths of a card's worth: usually, and at best. The best must stay below the least any
    /// store asks for a card, even when it sells four for the price of three, or one could carry cards from town to town for a living.
    /// </summary>
    public const int Usual = 50, Best = 65;

    public const int White = 0, Blue = 1, Black = 2, Red = 3, Green = 4, Middle = 8;
    public static readonly int[] Lands = [White, Blue, Black, Red, Green, Middle];

    static Taste Type(string words, string type) => new(words, x => x.TypeLine.Contains(type));
    static Taste Color(string words, string color) => new(words, x => x.Colors.Contains(color));

    /// <summary>All there is to be after. There are cards of every one of these in Alpha.</summary>
    public static readonly IReadOnlyList<Taste> Tastes =
    [
        Type("Walls", "Wall"), Type("Zombies", "Zombie"), Type("Auras", "Aura"), Type("artifacts", "Artifact"), Type("sorceries", "Sorcery"), Type("instants", "Instant"), Type("enchantments", "Enchantment"),
        Color("white cards", "W"), Color("blue cards", "U"), Color("black cards", "B"), Color("red cards", "R"), Color("green cards", "G"),
        new("cards that cost six mana or more", x => x.ManaValue >= 6), new("cards that cost one mana", x => x.ManaValue == 1), new("lands with something to say", x => x.TypeLine.Contains("Land")),
        new("cards whose names begin with S", x => x.Name.StartsWith('S')), new("cards with \u201cof\u201d in the name", x => x.Name.Contains(" of ")), new("creatures that cost two mana", x => x.ManaValue == 2 && x.TypeLine.Contains("Creature")),
    ];

    public static Terms Of(int seed, int shop, int land)
    {
        // The same each time: this kind of Random doesn't change from one version to the next.
        var chance = new Random(unchecked(seed * 7919 + shop * 104729 + 17));
        chance.Next();
        return new(land, chance.Next(Least, Most + 1), Tastes[chance.Next(Tastes.Count)]);
    }

    /// <summary>What is asked for a copy worth so much. It is rounded up, and what is given down.</summary>
    public int Asks(int worth) => Math.Max(2, (worth * Percent + 99) / 100);

    /// <summary>What is given for one: more for what the keeper is after, in the guild halls for each of four alike, and by the machine for one with a good slip.</summary>
    public static int Gives(int worth, bool well) => worth <= 0 ? 0 : Math.Max(1, worth * (well ? Best : Usual) / 100);

    /// <summary>What a card counts for where they only swap, in hundredths of its worth.</summary>
    public static int Counts(int worth, bool well) => worth * (well ? 88 : 75) / 100;

    /// <summary>Four alike go for the price of three.</summary>
    public int Four(int worth) => Asks(worth) * 3;
}
