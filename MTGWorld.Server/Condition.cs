namespace MTGWorld.Server;

/// <summary>How good a copy still is: its grade's name, from how much wear on, and what share of the card's price it is worth.</summary>
public sealed record Grade(string Name, int From, decimal Share);

/// <summary>
/// A kind of sleeve: what a deck of them costs, how likely a copy in one is to take a point of wear in a duel, and how many duels they last.
/// One with a <see cref="Key"/> is painted (<see cref="Swag"/>); any shop has it only if it is from there.
/// </summary>
public sealed record Sleeve(string Name, int Price, double Wear, int Duels, string Key = null, string From = Swag.Shop);

/// <summary>Cards are things: they wear and are sleeved. All the numbers of that are here.</summary>
public static class Condition
{
    public const int Ruined = 100;

    public static readonly Grade[] Grades =
    [
        new("Mint", 0, 1), new("Near Mint", 5, 0.86m), new("Lightly Played", 15, 0.66m),
        new("Moderately Played", 30, 0.46m), new("Heavily Played", 50, 0.29m), new("Damaged", 75, 0.16m),
    ];

    public static Grade Of(int wear) => Grades.Last(x => wear >= x.From);

    /// <summary>From this much wear on a copy can't be shuffled without a sleeve.</summary>
    public const int Ragged = 50;

    /// <summary>By kind; the first is none at all. Without one every duel wears a card by a point: a mint one is lightly played after fifteen, and too worn to shuffle after fifty.</summary>
    public static readonly Sleeve[] Sleeves =
    [
        new("No sleeves", 0, 1, 0), new("Penny sleeves", 15, 0.2, 30), new("Good sleeves", 60, 0.05, 90), new("Fine sleeves", 200, 0.01, 300),
        .. Swag.All.Where(x => x.Kind == "sleeves").Select(Painted),
    ];

    /// <summary>A painted sleeve does what a plain one of its price would: the more it cost, the better and the longer it keeps a card.</summary>
    static Sleeve Painted(SwagItem x) => x.Price < 60 ? new(x.Name, x.Price, 0.2, 25, x.Key, x.From)
        : new(x.Name, x.Price, Math.Round(0.05 - 0.04 * Math.Min(1, (x.Price - 60) / 140.0), 3), x.Price * 3 / 2, x.Key, x.From);

    /// <summary>What the price of a card counts for in a copy's: from fifty coins on wear costs more of it, as those who pay so much look closer.</summary>
    static double Closer(int price) => 1 + 0.5 * Math.Clamp(Math.Log10(Math.Max(1, price) / 50.0) / 1.5, 0, 1);

    /// <summary>
    /// Whether there are foils in this world. There are none for now, and this is the one switch: whatever holds a card (<see cref="Copy"/>, <see cref="NewCopy"/>,
    /// <see cref="PackCard"/> and the like) asks it, so that nothing is made, kept or read as a foil. The field goes all the way to the client, which still
    /// knows how to draw one, and the numbers below wait for it. What isn't there while it is off: the album's round of foils, and pressing.
    /// </summary>
    public static bool Foils => false;

    /// <summary>What a foil is worth, times a plain one, and how often a card that turns up is one.</summary>
    public const decimal Foil = 2;
    public const double FoilChance = 1 / 80.0;

    /// <summary>How many of a shop's wares have had an owner before.</summary>
    public const double UsedChance = 0.3;

    public static bool IsFoil(Random chance, double share = FoilChance) => chance.NextDouble() < share && Foils;

    /// <summary>How worn a card is that comes by this way. Most have been looked after; some have been in a pocket.</summary>
    public static int Worn(Random chance, string how)
    {
        int Up(int least, int most) => least + (int)(Math.Pow(chance.NextDouble(), 2) * (most - least + 1));
        return how switch { "starter" => Up(0, 8), "won" => Up(2, 40), "found" => Up(0, 55), "used" => Up(8, 70), _ => 0 };
    }

    /// <summary>The share of its card's price a copy is worth: it falls fast at first and then ever more slowly, and faster for a dear card.</summary>
    public static decimal Share(int wear, bool foil, bool fake, int price = 0) => fake ? 0 : (decimal)Math.Pow((double)Of(wear).Share, Closer(price)) * (foil && Foils ? Foil : 1);
}
