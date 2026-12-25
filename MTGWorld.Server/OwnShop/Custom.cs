using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>
/// A card on one of the player's own shelves. Worth is what it is worth as it is, and Seems what it would be worth if the label were true: Label is the
/// grade written on it, by its place in <see cref="Condition.Grades"/>. Known is for one that came over a counter, whose price everybody has seen.
/// </summary>
public sealed record OwnWare(int Copy, string Name, string Set, bool Foil, int Wear, int Label, int Price, int Worth, int Seems, DateTime Since, bool Known, bool Fake, int Craft, PoolCard Card)
{
    public int Grade => Array.IndexOf(Condition.Grades, Condition.Of(Wear));
    /// <summary>By how many grades the label flatters it.</summary>
    public int Flattery => Fake ? 0 : Math.Max(0, Grade - Label);
}

/// <summary>Something that happened in the shop, as facts: the client has the words. Seed settles who it was, if it wasn't a creature.</summary>
public sealed record OwnNews(string Kind, int Seed, string Creature = null, string Card = null, int Coins = 0, string With = null, int Count = 1);

/// <summary>Somebody who was sold something that wasn't what it said, and has yet to find out.</summary>
public sealed record Gripe(DateTime At, int Seed, string Creature, string Card, int Coins, bool Fake, int Fine);
public sealed record Went(string Name, DateTime At);
public sealed record Rush(string Set, DateTime Until);

/// <summary>
/// Who is standing before the counter. Yours is the player's number and Theirs the other's; Limit is how far they will go, which nobody is told, no more
/// than how many times they can be refused. Wants is buy, sell or talk; someone who sells has a card of their own with them.
/// </summary>
public sealed record Caller(int Seed, string Creature, string Wants, DateTime Came, int Copy = 0, string Name = null, string Set = null, bool Foil = false, int Wear = 0, int Label = 0, int Worth = 0,
    int Yours = 0, int Theirs = 0, int Limit = 0, int Patience = 0, bool Taste = false);

/// <summary>What the shop remembers from one day to the next, kept as json.</summary>
public sealed record OwnBooks
{
    /// <summary>What people say of it, from 0 to 100.</summary>
    public double Standing { get; set; } = Custom.Unknown;
    /// <summary>What is in the honesty box.</summary>
    public int Till { get; set; }
    /// <summary>How many shelves it has, each with room for <see cref="Custom.Spots"/> cards.</summary>
    public int Cases { get; set; } = 1;
    /// <summary>Whoever keeps burglars out: lock, dog, dragon.</summary>
    public List<string> Guards { get; set; } = [];
    public int Emblem { get; set; }
    public int Paint { get; set; }
    public int Paper { get; set; }
    public string Mat { get; set; }
    public List<string> Trophies { get; set; } = [];
    public Rush Rush { get; set; }
    public List<Gripe> Gripes { get; set; } = [];
    /// <summary>What has been sold of late: nobody wants what everybody has.</summary>
    public List<Went> Lately { get; set; } = [];
    public List<OwnNews> News { get; set; } = [];
    public Caller Caller { get; set; }
    public DateTime Called { get; set; }
    /// <summary>Which of the game's days it was when the player last came in, as the client says: prices go by it.</summary>
    public int Day { get; set; }
    public int Sales { get; set; }
    public long Earned { get; set; }

    public double Charm => Math.Min(0.15, 0.03 * Trophies.Count + (Mat is null ? 0 : 0.03));
    public bool Rushed(DateTime now) => Rush is { } r && now < r.Until;
}

/// <summary>What came of minding the shop: what was sold and for how much, what was carried off or torn up, and what the player's purse has to make good.</summary>
public sealed record Minded(IReadOnlyList<(OwnWare Ware, int Coins)> Sold, IReadOnlyList<OwnWare> Torn, OwnWare Stolen, int StolenCoins, int Refunded, int Owed);

/// <summary>
/// The rules of a shop of one's own, without the database: who comes, what they would pay, how they haggle, and what goes wrong. All chance and the
/// time come from the caller. Everything about money rests on <see cref="Share"/>: honest cards go for about what they are worth, and one that was
/// bought over a counter for no more than any store would give, so that nothing is to be had by carrying cards from one shop to the next.
/// </summary>
public static class Custom
{
    /// <summary>What the empty shop costs, what a shelf more does, and what keeps burglars out.</summary>
    public const int Price = 1200;
    public static readonly int[] Shelving = [0, 150, 350];
    public const int Spots = 12;
    public static readonly IReadOnlyDictionary<string, int> Guarding = new Dictionary<string, int> { ["lock"] = 80, ["dog"] = 220, ["dragon"] = 900 };
    /// <summary>How many of the burglars who come each of them sends away.</summary>
    static readonly Dictionary<string, double> Foils = new() { ["lock"] = 0.5, ["dog"] = 0.85, ["dragon"] = 1 };

    /// <summary>A day of the game, and how many of them are worked out at most for an absence, however long: three hours.</summary>
    public static readonly TimeSpan Day = TimeSpan.FromMinutes(Stores.Day);
    public const int MostDays = 18;
    /// <summary>How many come in a day while a hat stand minds the shop.</summary>
    public const double PerDay = 4;
    /// <summary>How much more of a card's worth they pay to a face than to a hat stand.</summary>
    public const double InPerson = 0.12;
    /// <summary>Between one who comes to the counter and the next, on other days and while a new set is out, and how long one waits there to be served.</summary>
    public static readonly TimeSpan Between = TimeSpan.FromSeconds(20), InRush = TimeSpan.FromSeconds(8), Waits = TimeSpan.FromSeconds(90);
    /// <summary>How long a new set is the talk of the town.</summary>
    public static readonly TimeSpan Talk = 4 * Day;

    public const double Unknown = 50;
    /// <summary>How often in a night somebody tries the window.</summary>
    const double Burglary = 0.12;
    /// <summary>How likely a flattering label is seen through at the counter, by how many grades it is out, and how likely it is later on; and the same for a fake, by its craft.</summary>
    static readonly double[] SeenThrough = [0, 0.35, 0.55, 0.75, 0.9, 1], FoundOut = [0, 0.5, 0.75, 0.9, 1, 1], FakeSeen = [0.75, 0.55, 0.35], FakeFound = [0.97, 0.93, 0.88];

    public sealed record Visitor(int Seed, string Creature, int Purse, double Keen, Taste Taste);

    public static Visitor Come(Random chance, IReadOnlyList<string> creatures, bool rush)
    {
        // Most have a purse for a common or two, and once in a while somebody has one for a dragon.
        var purse = chance.NextDouble() < 0.05 ? chance.Next(200, 1500) : 3 + (int)Math.Exp(3.2 + 1.1 * Normal(chance));
        return new(chance.Next(1, 1_000_000), creatures.Count > 0 && chance.NextDouble() < 0.4 ? creatures[chance.Next(creatures.Count)] : null, purse, 0.74 + 0.36 * chance.NextDouble(),
            chance.NextDouble() < (rush ? 0.3 : 0.6) ? Terms.Tastes[chance.Next(Terms.Tastes.Count)] : null);
    }

    static double Normal(Random chance) => Math.Sqrt(-2 * Math.Log(1 - chance.NextDouble())) * Math.Cos(2 * Math.PI * chance.NextDouble());

    static bool Likes(Visitor who, OwnWare x) => who.Taste is not null && x.Card is not null && who.Taste.Likes(x.Card);

    /// <summary>What share of a card's worth somebody would pay for it here and now, whatever is in their purse.</summary>
    public static double Share(Visitor who, OwnWare x, OwnBooks books, DateTime now, double more = 0) =>
        who.Keen + (Likes(who, x) ? 0.1 : 0) + (books.Standing - Unknown) / 50 * 0.06 + (books.Rushed(now) && x.Set == books.Rush.Set ? 0.12 : 0) + more
        - 0.08 * books.Lately.Count(l => l.Name == x.Name && now - l.At < 10 * Day);

    /// <summary>The most they would pay for it.</summary>
    public static int Limit(Visitor who, OwnWare x, OwnBooks books, DateTime now, double more = 0)
    {
        var most = (int)Math.Round(x.Seems * Share(who, x, books, now, more));
        return Math.Max(1, Math.Min(who.Purse, x.Known ? Math.Min(most, Terms.Gives(x.Seems, true)) : most));
    }

    /// <summary>Whether they so much as see it: what has stood there for days is part of the wall.</summary>
    static bool Sees(Random chance, OwnWare x, DateTime now) => (now - x.Since) / Day is var days && (days < 4 || chance.NextDouble() < 4 / days);

    /// <summary>What somebody takes from the shelf, with what they would pay for it at most: the dearest of what is worth it to them, if anything is, and else what came nearest.</summary>
    static (OwnWare Ware, int Limit) Choose(Random chance, Visitor who, IReadOnlyList<OwnWare> shelf, OwnBooks books, DateTime now, double more = 0)
    {
        var looked = shelf.Where(x => Sees(chance, x, now)).OrderBy(_ => chance.Next()).OrderByDescending(x => Likes(who, x)).Take(8).Select(x => (Ware: x, Limit: Limit(who, x, books, now, more))).ToList();
        return looked.Where(x => x.Limit >= x.Ware.Price).OrderByDescending(x => x.Ware.Price * (0.5 + chance.NextDouble())).Concat(looked.OrderByDescending(x => (double)x.Limit / x.Ware.Price)).FirstOrDefault();
    }

    static void Think(OwnBooks books, double better) => books.Standing = Math.Clamp(books.Standing + better, 0, 100);

    /// <summary>Whether whoever is about to pay sees that the card isn't what it says it is. The dearer it is, the closer they look.</summary>
    public static bool Noticed(Random chance, OwnWare x) => x.Fake ? chance.NextDouble() < FakeSeen[x.Craft] + Math.Min(0.6, x.Price / 250.0) : chance.NextDouble() < SeenThrough[Math.Min(5, x.Flattery)];

    /// <summary>It is sold: the word gets about, and if there was something the matter with it, somebody will be back.</summary>
    static void Pass(Random chance, OwnBooks books, Visitor who, OwnWare x, int coins, DateTime now)
    {
        books.Sales++;
        books.Earned += coins;
        books.Lately.RemoveAll(l => now - l.At > 10 * Day);
        books.Lately.Add(new(x.Name, now));
        if (x.Fake ? chance.NextDouble() < FakeFound[x.Craft] : chance.NextDouble() < FoundOut[Math.Min(5, x.Flattery)])
            books.Gripes.Add(new(now + chance.NextDouble() * 2 * Day, who.Seed, who.Creature, x.Name, coins, x.Fake, x.Fake ? Fakes.Fine(x.Worth, int.MaxValue) : 0));
        else if (x.Flattery == 0 && !x.Fake)
            Think(books, coins <= x.Worth * 1.05 ? 0.35 : 0.1);
    }

    /// <summary>How much of an absence is too much to be worked out.</summary>
    public static TimeSpan Shut(DateTime from, DateTime to) => to - from > MostDays * Day ? to - from - MostDays * Day : TimeSpan.Zero;

    /// <summary>Works out what became of the shop from one time to another, with nobody in it but a hat stand. Changes the books, and takes from the shelf what went.</summary>
    public static Minded Mind(OwnBooks books, List<OwnWare> shelf, DateTime from, DateTime to, Random chance, IReadOnlyList<string> creatures)
    {
        // The days beyond are days on which it was shut, and nothing gathered dust.
        var shut = Shut(from, to);
        from += shut;
        for (var n = 0; n < shelf.Count; n++)
            shelf[n] = shelf[n] with { Since = shelf[n].Since + shut };
        var (sold, torn, stolen, stolenCoins, refunded, owed) = (new List<(OwnWare, int)>(), new List<OwnWare>(), (OwnWare)null, 0, 0, 0);
        var nights = 0;
        for (var now = from; now < to; now += Day)
        {
            var part = Math.Min(1, (to - now) / Day);
            var rush = books.Rushed(now);
            var many = PerDay * part * (0.5 + books.Standing / 100) * (1 + books.Charm) * (rush ? 2 : 1);
            for (var left = many; left > 0; left--)
            {
                if (chance.NextDouble() >= left)
                    continue;
                var who = Come(chance, creatures, rush);
                var at = now + chance.NextDouble() * part * Day;
                var (x, limit) = Choose(chance, who, shelf, books, at);
                if (x is null)
                    books.News.Add(new("bare", who.Seed, who.Creature));
                else if (limit < x.Price)
                    books.News.Add(new(x.Price > who.Purse ? "poor" : "dear", who.Seed, who.Creature, x.Name, x.Price));
                else if (Noticed(chance, x))
                {
                    Think(books, x.Fake ? -9 : -5);
                    books.News.Add(new(x.Fake ? "fake" : "worn", who.Seed, who.Creature, x.Name));
                    if (x.Fake)
                    {
                        torn.Add(x);
                        shelf.Remove(x);
                    }
                }
                else
                {
                    sold.Add((x, x.Price));
                    shelf.Remove(x);
                    books.Till += x.Price;
                    Pass(chance, books, who, x, x.Price, at);
                    books.News.Add(new(rush && x.Set == books.Rush.Set ? "rush" : x.Price > x.Seems ? "above" : "sold", who.Seed, who.Creature, x.Name, x.Price));
                }
            }
            foreach (var g in books.Gripes.Where(g => g.At <= now + part * Day).ToList())
            {
                books.Gripes.Remove(g);
                Think(books, g.Fake ? -12 : -7);
                var (back, box) = (g.Coins + g.Fine, Math.Min(books.Till, g.Coins + g.Fine));
                books.Till -= box;
                refunded += back;
                owed += back - box;
                books.Earned -= back;
                books.News.Add(new(g.Fake ? "back fake" : "back worn", g.Seed, g.Creature, g.Card, back));
            }
            // A night has to be a whole one, or somebody who looks in often would have more of them.
            if (chance.NextDouble() < part * Burglary && (books.Till >= 10 || shelf.Count > 0) && nights++ < 3)
            {
                var who = Burglars[chance.Next(Burglars.Length)];
                if (books.Guards.OrderByDescending(g => Foils[g]).FirstOrDefault() is { } guard && chance.NextDouble() < Foils[guard])
                    books.News.Add(new($"foiled {guard}", chance.Next(1, 1_000_000), With: who));
                else if (stolen is null && shelf.Where(x => x.Worth <= NightModule.Dearest && !x.Fake).ToList() is { Count: > 0 } easy && (books.Till < 10 || chance.Next(2) == 0))
                {
                    stolen = easy[chance.Next(easy.Count)];
                    shelf.Remove(stolen);
                    books.News.Add(new("burgled card", chance.Next(1, 1_000_000), Card: stolen.Name, With: who));
                }
                else if (books.Till >= 10)
                {
                    var took = (int)(books.Till * (0.3 + 0.3 * chance.NextDouble()));
                    books.Till -= took;
                    stolenCoins += took;
                    books.News.Add(new("burgled", chance.Next(1, 1_000_000), Coins: took, With: who));
                }
            }
        }
        // The worst and the best are told, and of the rest as many as one cares to read.
        if (books.News.Count > MostNews)
        {
            var kept = books.News.OrderByDescending(Telling).Take(MostNews).ToHashSet(ReferenceEqualityComparer.Instance);
            var rest = books.News.Where(n => !kept.Contains(n)).ToList();
            books.News = [.. books.News.Where(kept.Contains), new("others", 1, Count: rest.Sum(n => n.Count), Coins: rest.Sum(n => n.Kind is "sold" or "above" or "rush" or "others" ? n.Coins : 0))];
        }
        return new(sold, torn, stolen, stolenCoins, refunded, owed);
    }

    /// <summary>The robbers who can climb through a window (NightModule knows them all).</summary>
    static readonly string[] Burglars = ["underwoods", "hush", "fingers", "lapel", "dimity"];
    public const int MostNews = 10;
    static int Telling(OwnNews n) => n.Kind switch { "sold" or "rush" or "above" => 1000 + n.Coins, "bare" => 10, "poor" or "dear" => 20 + Math.Min(200, n.Coins), "others" => -1, _ => 100_000 };

    /// <summary>
    /// Somebody comes to the counter in person. Half of them have picked something from the shelf, some have a card to sell, and the others only want to talk.
    /// They pay a little more to a face than to a hat stand.
    /// </summary>
    public static Caller Call(OwnBooks books, IReadOnlyList<OwnWare> shelf, DateTime now, Random chance, IReadOnlyList<string> creatures, Func<(string Name, string Set, int Wear, int Worth)?> offered)
    {
        var who = Come(chance, creatures, books.Rushed(now));
        var luck = chance.NextDouble();
        var patience = chance.Next(1, 4);
        if (luck < 0.22 && offered() is { } card)
        {
            var least = Math.Max(1, (int)Math.Ceiling(card.Worth * (0.67 + 0.13 * chance.NextDouble())));
            var asks = Math.Max(least, (int)Math.Round(card.Worth * (0.92 + 0.13 * chance.NextDouble())));
            return new(who.Seed, who.Creature, "sell", now, 0, card.Name, card.Set, false, card.Wear, Array.IndexOf(Condition.Grades, Condition.Of(card.Wear)), card.Worth, Math.Max(1, Terms.Gives(card.Worth, false)), asks, least, patience);
        }
        if (luck < 0.75 && Choose(chance, who, shelf, books, now, InPerson) is { Ware: { } x } found && found.Limit * 10 >= x.Price * 6)
        {
            var offer = found.Limit >= x.Price * 1.3 ? x.Price : Math.Clamp((int)Math.Round(found.Limit * (0.72 + 0.2 * chance.NextDouble())), 1, x.Price);
            return new(who.Seed, who.Creature, "buy", now, x.Copy, x.Name, x.Set, x.Foil, x.Wear, x.Label, x.Seems, x.Price, offer, found.Limit, patience, Likes(who, x));
        }
        return new(who.Seed, who.Creature, "talk", now);
    }

    /// <summary>
    /// The player answers: "take" agrees to what they say, "firm" stays where it is, "half" meets them halfway, "pack" throws in a pack worth so much, "no" lets them go.
    /// Gives the price it is settled at, or null; and the caller as they are now, or null if they are gone.
    /// </summary>
    public static (Caller Caller, int? Price, string Said) Haggle(Caller c, string move, Random chance, int pack = 0)
    {
        var buys = c.Wants == "buy";
        bool Fine(int price, int limit) => buys ? price <= limit : price >= limit;
        int Toward(int limit, double by) => c.Theirs + (int)(buys ? Math.Ceiling((limit - c.Theirs) * by) : Math.Floor((limit - c.Theirs) * by));
        switch (move)
        {
            case "take":
                return (null, c.Theirs, "deal");
            case "no":
                return (null, null, "gone");
            case "pack" when buys && pack > 0:
                // It is worth more to them than it says on the wrapper costs them to admit.
                return (null, Math.Min(c.Yours, c.Limit + (int)(pack * 0.6)), "pack");
            case "half":
                var mid = (int)Math.Round((c.Yours + c.Theirs) / 2.0, buys ? MidpointRounding.ToPositiveInfinity : MidpointRounding.ToNegativeInfinity);
                if (Fine(mid, c.Limit))
                    return (null, mid, "half");
                return c.Patience <= 0 ? (null, null, "left") : (c with { Yours = mid, Theirs = Toward(c.Limit, 0.8), Patience = c.Patience - 1 }, null, "closer");
            case "firm":
                if (Fine(c.Yours, c.Limit) && (c.Patience <= 1 || chance.NextDouble() < 0.6))
                    return (null, c.Yours, "yielded");
                if (c.Patience <= 0)
                    return (null, null, "left");
                return (c with { Theirs = Toward(c.Limit, 0.6), Patience = c.Patience - 1 }, null, c.Patience == 1 ? "last" : "more");
            default:
                throw new RefusedException("The customer doesn\u2019t understand that offer.");
        }
    }

    /// <summary>A sale at the counter: whether it is seen through there and then, and what comes of it if not.</summary>
    public static bool Sell(OwnBooks books, Caller c, OwnWare x, int price, DateTime now, Random chance, bool pack)
    {
        if (Noticed(chance, x))
        {
            Think(books, x.Fake ? -9 : -5);
            return false;
        }
        books.Till += price;
        Pass(chance, books, new(c.Seed, c.Creature, 0, 0, null), x, price, now);
        if (pack)
            Think(books, 2);
        return true;
    }

    public static void Sulk(OwnBooks books) => Think(books, -0.4);
}
