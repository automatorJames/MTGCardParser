namespace MTGWorld.Server;

/// <summary>How good a copy still is: its grade's name, from how much wear on, and what share of the card's price it is worth.</summary>
public sealed record Grade(string Name, int From, decimal Share);

/// <summary>A kind of sleeve: what a deck of them costs, how likely a copy in one is to take a point of wear in a duel, and how many duels they last.</summary>
public sealed record Sleeve(string Name, int Price, double Wear, int Duels);

/// <summary>Cards are things: they wear, are sleeved, and once in a while they shine. All the numbers of that are here.</summary>
public static class Condition
{
    public const int Ruined = 100;

    public static readonly Grade[] Grades =
    [
        new("Mint", 0, 1), new("Near Mint", 5, 0.95m), new("Lightly Played", 15, 0.8m),
        new("Moderately Played", 30, 0.55m), new("Heavily Played", 50, 0.3m), new("Damaged", 75, 0.12m),
    ];

    public static Grade Of(int wear) => Grades.Last(x => wear >= x.From);

    /// <summary>From this much wear on a copy can't be shuffled without a sleeve.</summary>
    public const int Ragged = 50;

    /// <summary>By kind; the first is none at all. Unsleeved, a mint card is lightly played after thirty duels.</summary>
    public static readonly Sleeve[] Sleeves =
    [
        new("No sleeves", 0, 0.5, 0), new("Penny sleeves", 15, 0.2, 30), new("Good sleeves", 60, 0.05, 90), new("Fine sleeves", 200, 0.01, 300),
    ];

    /// <summary>What a foil is worth, times a plain one, and how often a card that turns up is one.</summary>
    public const decimal Foil = 2;
    public const double FoilChance = 1 / 80.0;

    /// <summary>How many of a shop's wares have had an owner before.</summary>
    public const double UsedChance = 0.3;

    public static bool IsFoil(Random chance) => chance.NextDouble() < FoilChance;

    /// <summary>How worn a card is that comes by this way. Most have been looked after; some have been in a pocket.</summary>
    public static int Worn(Random chance, string how)
    {
        int Up(int least, int most) => least + (int)(Math.Pow(chance.NextDouble(), 2) * (most - least + 1));
        return how switch { "starter" => Up(0, 8), "won" => Up(2, 40), "found" => Up(0, 55), "used" => Up(8, 70), _ => 0 };
    }

    /// <summary>The share of its card's price a copy is worth.</summary>
    public static decimal Share(int wear, bool foil, bool fake) => fake ? 0 : Of(wear).Share * (foil ? Foil : 1);
}
