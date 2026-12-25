using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>
/// Somebody who does nothing but trade, and knows far more than a player can: what lies on every shelf and what every keeper gives for
/// everything. What they make in a day is the most there is in it: it must be a living, and a thin one.
/// </summary>
[Collection(WithCards.Name)]
public sealed class TradeRouteTests(Cards cards, ITestOutputHelper output)
{
    /// <summary>How many counters one gets to in a day of the game, which is ten minutes: the towns lie some forty tiles apart, and there is a street to walk down in each.</summary>
    const int Visits = 12;
    static readonly int[] Lands = [4, 0, 1, 2, 3, 8, 4, 0, 1, 2, 3, 0];

    sealed record Held(string Name, string Set, bool Foil, int Wear)
    {
        public Dictionary<int, int> Paid { get; } = [];
        public Copy As(int id) => new(id, Name, Set, Foil, false, Wear, false, 0, 0, default, null, null, 0, 0);
    }

    sealed class Town
    {
        public int Id; public Terms Terms; public Place Place; public List<Ware> Shelf; public string Missing; public int Given = -1;
        public Collector Who; public List<SwapOffer> Folder;
    }

    sealed class Trader(Cards cards, Stores stores, Collectors collectors, int seed, int coins, int released, int grade)
    {
        readonly Random _chance = new(seed * 31 + 7);
        readonly List<Town> _towns = [.. Lands.Select((land, i) => new Town { Id = 18 + i, Terms = Terms.Of(seed, 18 + i, land), Who = i is 1 or 3 or 5 or 8 ? Collectors.All[(i + seed) % Collectors.All.Count] : null })];
        readonly List<Held> _held = [];
        readonly Dictionary<(string, string, bool, int, int), int> _known = [];
        public int Coins { get; private set; } = coins;
        public int Deals { get; private set; }
        public readonly Dictionary<string, int> From = [];

        Market Market => cards.Market;
        bool Likes(Town t, string name) => t.Terms.Taste.Likes(cards.Pool.Card(name));
        int Here(Town t, Held x)
        {
            var key = (x.Name, x.Set, x.Foil, x.Wear, t.Id);
            return _known.TryGetValue(key, out var worth) ? worth : _known[key] = Market.Here(t.Place, x.Name, x.Set, x.Wear, x.Foil);
        }
        static int Cap(Town t, Held x, int gives) => x.Paid.TryGetValue(t.Id, out var paid) ? Math.Min(paid, gives) : gives;
        int Counts(Town t, Held x) => Cap(t, x, Terms.Counts(Here(t, x), Likes(t, x.Name)));
        int Longs(Town t, Held x) => t.Missing == x.Name ? Cap(t, x, Market.Longs(t.Place, x.As(0))) : 0;
        /// <summary>What a town gives for it in coins, with four alike counting as such in the guild halls.</summary>
        int Gives(Town t, Held x) => Math.Max(Longs(t, x), t.Terms.Land == Terms.Green ? 0 : Cap(t, x, Terms.Gives(Here(t, x), Likes(t, x.Name) || t.Terms.Land == Terms.White && _held.Count(h => h.Name == x.Name) >= 4)));
        int Best(Held x, Town but = null) => _towns.Where(t => t != but).Max(t => Gives(t, x));
        static Held One(Ware x) => new(x.Name, x.Set, x.Foil, x.Wear);

        public void Day(int day)
        {
            _known.Clear();
            foreach (var t in _towns)
            {
                t.Place = new(seed, t.Id, t.Terms.Land, day, released);
                t.Shelf = [.. stores.Stock(_chance, t.Place, grade, [.. _towns.Where(o => o != t).OrderBy(o => Math.Abs(o.Id - t.Id)).Take(4).Select(o => o.Id)]).SelectMany(x => Enumerable.Repeat(x with { Count = 1 }, x.Count))];
                t.Missing = t.Given == Market.Spell(t.Place) || Market.Missing(t.Place) is not { } name || t.Shelf.Any(x => x.Name == name) ? null : name;
                t.Folder = t.Who is null ? null : [.. collectors.Draw(_chance, t.Who, day / 2, released)];
            }
            Town here = null;
            for (var n = 0; n < Visits; n++)
            {
                here = _towns.Where(t => t != here).MaxBy(Promise);
                Visit(here);
            }
        }

        /// <summary>What it seems good for to go there: what is best sold there, and what may be bought for less than it brings elsewhere.</summary>
        int Promise(Town t)
        {
            var sells = _held.Sum(x => Gives(t, x) is var gives && gives >= Best(x) ? gives : 0);
            var purse = Coins + sells;
            var buys = 0;
            if (t.Terms.Land != Terms.Green)
                foreach (var (asks, gain) in t.Shelf.Select(x => (Asks: t.Terms.Asks(Here(t, One(x))), Best: Best(One(x), t))).Select(x => (x.Asks, Gain: x.Best - x.Asks)).Where(x => x.Gain > 0).OrderByDescending(x => x.Gain))
                    if (asks <= purse)
                        (purse, buys) = (purse - asks, buys + gain);
            return sells / 4 + buys;
        }

        void Earn(string how, int coins) { Coins += coins; Deals++; From[how] = From.GetValueOrDefault(how) + coins; }

        void Visit(Town t)
        {
            // Whatever is missing is handed over first, and what will never bring more is sold.
            if (_held.Where(x => x.Name == t.Missing).MaxBy(x => Longs(t, x)) is { } sought && Longs(t, sought) >= Best(sought))
            {
                Earn("missing", Longs(t, sought));
                _held.Remove(sought);
                (t.Missing, t.Given) = (null, Market.Spell(t.Place));
            }
            foreach (var x in _held.Where(x => Gives(t, x) is > 0 and var gives && gives >= Best(x)).ToList())
            {
                Earn("sold", Gives(t, x));
                _held.Remove(x);
            }
            if (t.Terms.Land == Terms.Green)
                Branch(t);
            else
                Buy(t);
            Folder(t);
        }

        void Buy(Town t)
        {
            // Four for the price of three, where they would bring more than that.
            if (t.Terms.Land == Terms.White)
                foreach (var pile in t.Shelf.GroupBy(x => x).Where(x => x.Count() >= 4).ToList())
                {
                    var (four, one) = (t.Terms.Four(Here(t, One(pile.Key))), One(pile.Key));
                    if (four > Coins || Best(one, t) * 4 <= four)
                        continue;
                    Earn("bought", -four);
                    for (var i = 0; i < 4; i++)
                    {
                        t.Shelf.Remove(pile.Key);
                        var got = One(pile.Key);
                        got.Paid[t.Id] = four * (i + 1) / 4 - four * i / 4;
                        _held.Add(got);
                    }
                }
            foreach (var x in t.Shelf.OrderByDescending(x => Best(One(x), t) - t.Terms.Asks(Here(t, One(x)))).ToList())
            {
                var (got, asks) = (One(x), t.Terms.Asks(Here(t, One(x))));
                if (Best(got, t) <= asks || asks > Coins)
                    continue;
                Earn("bought", -asks);
                got.Paid[t.Id] = asks;
                _held.Add(got);
                t.Shelf.Remove(x);
            }
        }

        /// <summary>Cards for a card, up in the trees: what counts for most beside what it would bring goes on the scales first.</summary>
        void Branch(Town t)
        {
            foreach (var x in t.Shelf.OrderByDescending(x => Best(One(x), t)).ToList())
            {
                var (got, asks, on, sum) = (One(x), t.Terms.Asks(Here(t, One(x))), new List<Held>(), 0);
                foreach (var h in _held.OrderByDescending(h => (double)Counts(t, h) / Math.Max(1, Best(h, t))))
                    if (sum < asks)
                    {
                        sum += Counts(t, h);
                        on.Add(h);
                    }
                if (sum < asks || on.Sum(h => Best(h, t)) >= Best(got, t))
                    continue;
                on.ForEach(h => _held.Remove(h));
                got.Paid[t.Id] = asks;
                _held.Add(got);
                t.Shelf.Remove(x);
                Deals++;
            }
        }

        void Folder(Town t)
        {
            if (t.Folder is not { Count: > 0 })
                return;
            var counts = collectors.Counts(t.Who, [.. _held.Select((x, i) => x.As(i + 1))]);
            var fit = counts.Select(c => (Held: _held[c.Key - 1], Counts: c.Value)).OrderByDescending(x => (double)x.Counts / Math.Max(1, Best(x.Held))).Take(Collectors.Most).ToList();
            foreach (var offer in t.Folder.OrderByDescending(x => x.Worth))
                for (var n = Collectors.Least; n <= fit.Count; n++)
                {
                    var (given, got) = (fit.Take(n).ToList(), new Held(offer.Name, offer.Set, false, 0));
                    if (!Collectors.Fair(given.Sum(x => x.Counts), offer) || given.Sum(x => Best(x.Held)) >= Best(got))
                        continue;
                    foreach (var shop in given.SelectMany(x => x.Held.Paid.Keys).Distinct())
                        got.Paid[shop] = given.Sum(x => x.Held.Paid.TryGetValue(shop, out var paid) ? paid : Market.Worth(x.Held.As(0)) / 2);
                    given.ForEach(x => _held.Remove(x.Held));
                    _held.Add(got);
                    t.Folder = null;
                    Deals++;
                    return;
                }
        }

        /// <summary>The purse, with what is still in the bag at what it would bring.</summary>
        public int Worth => Coins + _held.Sum(x => Best(x));
    }

    [Theory]
    [InlineData(200, 0, 0)]
    [InlineData(1000, 3, 0)]
    [InlineData(5000, 8, 1)]
    public void The_best_trading_route_is_a_living_but_a_thin_one(int coins, int released, int grade)
    {
        var stores = ((StoresModule)cards.Services.GetService(typeof(StoresModule))).Stores;
        var collectors = (Collectors)cards.Services.GetService(typeof(Collectors));
        const int days = 40;
        var made = new List<double>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var trader = new Trader(cards, stores, collectors, seed, coins, released, grade);
            var half = 0;
            for (var day = 0; day < days; day++)
            {
                trader.Day(day);
                if (day == days / 2 - 1)
                    half = trader.Worth;
            }
            made.Add((trader.Worth - coins) / (double)(days * Visits));
            output.WriteLine($"world {seed}: {coins} coins, {half} after {days / 2} days, {trader.Worth} after {days}: {made[^1]:0.0} a visit, {trader.Deals} deals; {string.Join(", ", trader.From.Select(x => $"{x.Key} {x.Value}"))}");
            // It doesn't run away with one: the second half brings about what the first did.
            Assert.True(trader.Worth - half < (half - coins) * 2.5 + 400, $"{coins}, {half}, {trader.Worth}");
        }
        // The least of duels pays eighteen, and a card with it. Whoever has more to begin with makes no more of it, as there is only so much to be had.
        Assert.InRange(made.Average(), 2, 9);
        Assert.True(made.Min() > 0, $"{made.Min()}");
    }
}
