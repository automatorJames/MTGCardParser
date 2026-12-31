namespace MTGWorld.Server;

/// <summary>
/// A card on the block. Four of the townsfolk are after it, each up to a limit nobody is told; Leader is the one of them who has
/// bid most (0 to 3), <see cref="You"/> for the player, or null where nobody has yet. Won is whether the player got it, once it is over.
/// </summary>
public sealed record Lot(string Name, string Set, bool Foil, int Worth, int Bid, int? Leader, IReadOnlyList<int> Limits, bool? Won = null)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;

    public const int You = -1;
    public int Step => Math.Max(1, Worth / 20);
    /// <summary>The least that may be bid now.</summary>
    public int Next => Leader is null ? Bid : Bid + Step;
}

/// <summary>Something said at the auction: who bid how much.</summary>
public sealed record Bidding(int Who, int Bid);

/// <summary>A card on the doubtful tray. Whether it is a fake is not told until it is paid for, but its flaw is there to be seen.</summary>
public sealed record Doubt(int Id, string Name, string Set, int Wear, int Price, bool Fake, string Flaw = null);

/// <summary>A throw at the anvil: what for, for how much, and the player's two dice. The keeper throws when the player has settled for theirs.</summary>
public sealed record Throw(string Prize, int Stake, int[] Yours);

/// <summary>What there is to do in a store past buying and selling, as rules: chance and the numbers come from the caller.</summary>
public static class Stalls
{
    public const int Rivals = 4;
    /// <summary>What a doubtful card costs, in hundredths of what it would be worth, and what the dearest of them pretends to be worth.</summary>
    public const int Doubtful = 46, Modest = 120;

    /// <summary>A lot as it is put up. Somebody always wants it badly enough that it goes for more than any store would give for it.</summary>
    public static Lot PutUp(string name, string set, bool foil, int worth, Random chance)
    {
        var limits = Enumerable.Range(0, Rivals).Select(_ => (int)Math.Ceiling(worth * (0.45 + 0.6 * chance.NextDouble()))).ToArray();
        var keen = chance.Next(Rivals);
        limits[keen] = Math.Max(limits[keen], (int)Math.Ceiling(worth * 0.75));
        return new Lot(name, set, foil, worth, Math.Max(1, worth * 2 / 5), null, limits);
    }

    /// <summary>The player bids. One or two of the others may go higher; if none will, it is sold.</summary>
    public static (Lot Lot, IReadOnlyList<Bidding> Said) Bid(Lot lot, int bid, Random chance)
    {
        if (lot.Won is not null)
            throw new RefusedException("That one is gone.");
        if (lot.Leader == Lot.You)
            throw new RefusedException("The highest bid is yours already. Don\u2019t bid against yourself!");
        if (bid < lot.Next)
            throw new RefusedException($"The bid is at {lot.Next}.");
        lot = lot with { Bid = bid, Leader = Lot.You };
        var said = new List<Bidding>();
        while (Higher(lot) is { Count: > 0 } keen && (said.Count == 0 || said.Count < 3 && chance.Next(5) < 2))
        {
            var who = keen[chance.Next(keen.Count)];
            lot = lot with { Bid = lot.Bid + lot.Step, Leader = who };
            said.Add(new Bidding(who, lot.Bid));
        }
        return (lot.Leader == Lot.You ? lot with { Won = true } : lot, said);
    }

    /// <summary>The player lets it go, and the others have it out among themselves.</summary>
    public static (Lot Lot, IReadOnlyList<Bidding> Said) Leave(Lot lot, Random chance)
    {
        if (lot.Won is not null)
            throw new RefusedException("That one is gone.");
        var said = new List<Bidding>();
        while (Higher(lot) is { Count: > 0 } keen)
        {
            var who = keen[chance.Next(keen.Count)];
            lot = lot with { Bid = lot.Next, Leader = who };
            said.Add(new Bidding(who, lot.Bid));
        }
        return (lot with { Won = false }, said);
    }

    static List<int> Higher(Lot lot) => [.. Enumerable.Range(0, lot.Limits.Count).Where(x => x != lot.Leader && lot.Limits[x] >= lot.Next)];

    public static int[] Dice(Random chance) => [chance.Next(1, 7), chance.Next(1, 7)];

    /// <summary>The keeper wins when both have the same.</summary>
    public static bool Wins(int[] yours, int[] theirs) => yours.Sum() > theirs.Sum();

    /// <summary>What is staked for a prize that would cost so much. With the one die thrown again the player wins a little more than every other time.</summary>
    public static int Stake(int price) => Math.Max(3, (price * 62 + 99) / 100);

    /// <summary>A grade out of ten in halves, by the wear, with a little to spare for how the machine feels.</summary>
    public static decimal Score(int wear, Random chance) => Math.Clamp(Math.Round((10m - wear * 0.095m - (decimal)chance.NextDouble() * 0.7m) * 2, MidpointRounding.AwayFromZero) / 2, 1, 10);

    /// <summary>From this grade on the machine pays well for a card.</summary>
    public const decimal Fine = 9;
}
