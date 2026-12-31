using Microsoft.Extensions.DependencyInjection;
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
    /// <summary>How many hidden caches somebody comes upon in a day who looks for them besides.</summary>
    const int Finds = 2;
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
        public List<(TradeMind Mind, List<TradeCard> Binder)> Binders = [];
        public List<Lot> Lots; public List<Doubt> Tray; public Posted Sought;
    }

    sealed class Trader(Cards cards, Stores stores, Collectors collectors, int seed, int coins, int released, int grade, BountyBoards boards = null, MarketModule night = null, CachesModule walks = null, Traders traders = null, CupDecks decks = null)
    {
        readonly Random _chance = new(seed * 31 + 7);
        readonly List<Town> _towns = [.. Lands.Select((land, i) => new Town { Id = 18 + i, Terms = Terms.Of(seed, 18 + i, land), Who = i is 1 or 3 or 5 or 8 ? Collectors.All[(i + seed) % Collectors.All.Count] : null })];
        readonly List<Held> _held = [];
        readonly Dictionary<(string, string, bool, int, int), int> _known = [];
        public int Coins { get; private set; } = coins;
        public int Deals { get; private set; }
        public readonly Dictionary<string, int> From = [];
        /// <summary>Bounties for cards that have been taken, and those written ones that are done.</summary>
        readonly List<Posted> _taken = [];
        readonly HashSet<string> _done = [];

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
        /// <param name="more">Of a card a keeper is missing they want one, and no second.</param>
        int Gives(Town t, Held x, bool more = false) => Math.Max(more ? 0 : Longs(t, x), t.Terms.Land == Terms.Green ? 0 : Cap(t, x, Terms.Gives(Here(t, x), Likes(t, x.Name) || t.Terms.Land == Terms.White && _held.Count(h => h.Name == x.Name) >= 4)));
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
                t.Binders = traders is null ? [] : [.. People(t).Select(who => traders.Mind(seed, who, released)).Select(mind => (mind, traders.Draw(_people, mind.Taste, released).ToList()))];
                if (boards is null)
                    continue;
                t.Lots = t.Terms.Land == Terms.Blue ? [.. stores.Lots(_chance, grade, t.Place)] : [];
                t.Tray = t.Terms.Land == Terms.Black ? [.. stores.Tray(_chance, grade, t.Place)] : [];
                t.Sought = boards.Draw(_chance, t.Terms.Land, released, _done.Concat(_towns.Where(o => o != t && o.Sought is not null).Select(o => o.Sought.Bounty.Id)).ToHashSet(), _done).FirstOrDefault(x => x.Bounty.Kind == BountyBoards.Collect);
            }
            if (night is not null && _chance.Next(3) == 0)
                Night();
            if (walks is not null)
                Smash(day);
            Walk();
            Town here = null;
            for (var n = 0; n < Visits; n++)
            {
                here = _towns.Where(t => t != here).MaxBy(Promise);
                Visit(here);
            }
        }

        /// <summary>Who wants to trade on a day of those about in the shop of a town and of those at its tables: of either nobody, one of them or two (src/world/trade/traders.ts).</summary>
        IEnumerable<string> People(Town t) => new[] { (Spot: "store", Of: 6), (Spot: "hall", Of: 4) }.SelectMany(x => Enumerable.Range(1, x.Of).OrderBy(_ => _people.Next()).Take(_people.Next(100) switch { < 35 => 0, < 80 => 1, _ => 2 }).Select(n => $"{t.Id}/{x.Spot}/{n}"));

        /// <summary>Dice of their own, so that with them and without them everything else falls out alike.</summary>
        readonly Random _people = new(seed * 31 + 7);
        readonly Random _luck = new(seed * 17 + 3);
        (int Card, int Splendid) _since = (-100, -100);
        /// <summary>Everything on the way is broken as well, some sixty things in a day, and what was in them is sold with the rest.</summary>
        void Smash(int day)
        {
            for (var (i, purses) = (0, 0); i < 60; i++)
            {
                var what = Marvels.Inside(_luck, purses, (day - _since.Card) * Marvels.DayMinutes >= Marvels.CardMinutes, (day - _since.Splendid) * Marvels.DayMinutes >= Marvels.SplendidMinutes);
                if (what == "coins")
                {
                    purses++;
                    Earn("smashed", _luck.Next(1, Marvels.MostCoins + 1));
                }
                if (what is not ("card" or "splendid") || Market.Draw(_luck, what == "splendid" ? 2 : 0, released, x => x.Price < Market.Precious) is not { } card)
                    continue;
                _since = what == "card" ? (day, _since.Splendid) : (_since.Card, day);
                _held.Add(new(card.Name, null, what == "splendid", what == "splendid" ? 0 : 20));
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

        readonly Queue<string> _caches = new(walks is null ? [] : CachesModule.Nooks.Select(x => $"nook/{x}").Concat(Enumerable.Range(0, released + 1).SelectMany(s => Enumerable.Range(0, s == 0 ? CachesModule.First : CachesModule.More).Select(n => $"{s}/{n}"))));
        /// <summary>So many hiding places are all that anybody comes upon in a day who has other things to do, until there are none left.</summary>
        void Walk()
        {
            for (var n = 0; n < Finds && _caches.TryDequeue(out var id); n++)
            {
                var hoard = walks.Draw(_chance, id, released, null, new HashSet<string>());
                Earn("caches", hoard.Coins);
                _held.AddRange(hoard.Cards.Select(x => new Held(x.Name, x.Set, x.Foil, x.Wear)));
            }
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
            foreach (var (mind, binder) in t.Binders)
                Binder(mind, binder);
            t.Binders = [];
            if (boards is null)
                return;
            foreach (var lot in t.Lots.ToList())
                Bid(t, lot);
            foreach (var x in t.Tray.ToList())
            {
                var real = new Held(x.Name, x.Set, false, x.Wear);
                if (x.Price > Coins || (Best(real, t) + Math.Clamp(Market.Worth(x.Name, x.Wear, false) * 4 / 100, 1, MarketModule.Paper)) / 2 <= x.Price)
                    continue;
                Earn("tray", -x.Price);
                t.Tray.Remove(x);
                if (x.Fake)
                    Earn("tray", Math.Clamp(Market.Worth(x.Name, x.Wear, false) * 4 / 100, 1, MarketModule.Paper));
                else
                    Bag(real, t, x.Price);
            }
            if (t.Sought is not null)
            {
                // The oldest is given up for a new one.
                if (_taken.Count == BountyModule.Most)
                    _taken.RemoveAt(0);
                _taken.Add(t.Sought);
                t.Sought = null;
            }
            foreach (var x in _taken.ToList())
                HandIn(t, x);
        }

        void Bag(Held x, Town t, int paid) { x.Paid[t.Id] = paid; _held.Add(x); }

        /// <summary>As long as it would still bring more elsewhere, one goes on.</summary>
        void Bid(Town t, Lot lot)
        {
            var got = new Held(lot.Name, lot.Set, lot.Foil, 0);
            t.Lots.Remove(lot);
            while (lot.Won is null && lot.Next < Best(got, t) && lot.Next <= Coins)
                (lot, _) = Stalls.Bid(lot, lot.Next, _chance);
            if (lot.Won != true)
                return;
            Earn("auction", -lot.Bid);
            Bag(got, t, lot.Bid);
        }

        /// <summary>For a bounty that asks for cards, those that cost least beside what is paid for them: out of the bag, or off this very shelf.</summary>
        void HandIn(Town t, Posted x)
        {
            var wants = x.Bounty.Wants;
            int Worth(Held h) => Market.Worth(h.Name, h.Wear, h.Foil);
            var fit = _held.Select(h => (Held: h, Costs: Best(h), Ware: (Ware)null)).Concat(t.Terms.Land == Terms.Green ? [] : t.Shelf.Select(w => (Held: One(w), Costs: t.Terms.Asks(Here(t, One(w))), Ware: w)))
                .Where(h => boards.Fits(wants, h.Held.As(1))).OrderBy(h => h.Costs - Worth(h.Held) * x.Prize.Share / 100).ToList();
            if (wants.Different)
                fit = [.. fit.DistinctBy(h => h.Held.Name)];
            fit = [.. fit.Take(wants.Count)];
            var prize = (x.Prize.Card is { } card ? Best(new Held(card, x.Prize.Set, x.Prize.Foil, 0)) : 0) + (x.Prize.Pack is { } pack ? (int)Pack.Worth(((Calendar)cards.Calendar).Set(pack), Market) / 2 : 0);
            var (spent, pays) = (fit.Where(h => h.Ware is not null).Sum(h => h.Costs), x.Prize.For(fit.Sum(h => Worth(h.Held))));
            if (fit.Count < wants.Count || spent > Coins || pays + prize <= fit.Sum(h => h.Costs))
                return;
            foreach (var h in fit)
                if (h.Ware is null) _held.Remove(h.Held); else t.Shelf.Remove(h.Ware);
            Earn(x.Key.StartsWith("made-") ? "bounties" : "written bounties", pays + prize - spent);
            _taken.Remove(x);
            _done.Add(x.Bounty.Id);
        }

        /// <summary>The stalls of the night market, with an eye that no flaw escapes.</summary>
        void Night()
        {
            var stock = night.Draw(_chance, released, []);
            foreach (var x in stock.Pawned.Concat(stock.Doubtful.Where(x => x.Flaw is null)))
                if (new Held(x.Name, x.Set, x.Foil, x.Wear) is var got && x.Price <= Coins && Best(got) > x.Price)
                {
                    Earn("night", -x.Price);
                    _held.Add(got);
                }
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
            // A deck ready made, if there were ever one whose cards bring more than it costs.
            foreach (var deck in decks?.Shelf(seed, t.Id, t.Place.Day, grade, released) ?? [])
            {
                var (price, parts) = (decks.Price(deck), deck.Cards.Concat(deck.Beside).Where(x => !Starters.IsFree(x.Name)).SelectMany(x => Enumerable.Range(0, x.Count).Select(_ => new Held(x.Name, cards.Store.Printings.Of(x.Name, released), false, 0))).ToList());
                if (price > Coins || parts.GroupBy(x => x.Name).Sum(x => Best(x.First(), t) + (x.Count() - 1) * _towns.Max(o => Gives(o, x.First(), true))) <= price)
                    continue;
                Earn("decks", -price);
                foreach (var x in parts)
                    Bag(x, t, price * Market.Worth(x.As(0)) / decks.Worth(deck));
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

        /// <summary>With somebody who has a binder: the one card of theirs that brings most more than what goes for it, down to the last coin of what they would take.</summary>
        void Binder(TradeMind mind, List<TradeCard> binder)
        {
            var all = _held.Select((x, i) => (Held: x, Counts: traders.Counts(mind.Taste, x.As(i + 1)), Best: Best(x))).Where(x => x.Counts > 0).OrderByDescending(x => (double)x.Counts / Math.Max(1, x.Best)).Take(24).ToList();
            var piles = all.Select(x => (Held: new List<Held> { x.Held }, x.Counts, x.Best)).ToList();
            foreach (var x in all)
                piles.AddRange(piles.Where(p => p.Held.Count < Traders.MostYours && !p.Held.Contains(x.Held)).Take(3000).Select(p => (Held: p.Held.Append(x.Held).ToList(), p.Counts + x.Counts, p.Best + x.Best)).ToList());
            var deal = (from card in binder let got = new Held(card.Name, card.Set, card.Foil, card.Wear) let brings = Best(got) let needs = Traders.Needs(traders.Worth(card), mind.Share)
                        from pile in piles where pile.Counts >= needs && pile.Best < brings select (Got: got, pile.Held, Gain: brings - pile.Best)).OrderByDescending(x => x.Gain).FirstOrDefault();
            if (deal.Got is null)
                return;
            foreach (var shop in deal.Held.SelectMany(x => x.Paid.Keys).Distinct())
                deal.Got.Paid[shop] = deal.Held.Sum(x => x.Paid.TryGetValue(shop, out var paid) ? paid : Market.Worth(x.As(0)) / 2);
            deal.Held.ForEach(x => _held.Remove(x));
            _held.Add(deal.Got);
            Deals++;
            Traded[mind.Nature.Key] = Traded.GetValueOrDefault(mind.Nature.Key) + deal.Gain;
        }
        /// <summary>What was gained in trades with people of each nature.</summary>
        public readonly Dictionary<string, int> Traded = [];

        /// <summary>The purse, with what is still in the bag at what it would bring.</summary>
        public int Worth => Coins + _held.Sum(x => Best(x));
    }

    /// <summary>
    /// Every counter, block, tray, board and stall there is, by somebody who knows it all and does the best that can be done each day. What they
    /// make is held against somebody who duels four times in a day and wins three of them, and never sells a card. What is found on the way, in
    /// hiding places and in what one breaks, both of them find: that is to be worth no more than one more duel won in a day.
    /// </summary>
    [Theory]
    [InlineData(200, 0, 0)]
    [InlineData(2000, 8, 1)]
    [InlineData(10000, 20, 2)]
    public void Playing_pays_better_than_the_sharpest_trader_lives(int coins, int released, int grade)
    {
        var stores = ((StoresModule)cards.Services.GetService(typeof(StoresModule))).Stores;
        var collectors = (Collectors)cards.Services.GetService(typeof(Collectors));
        var boards = ((BountyModule)cards.Services.GetService(typeof(BountyModule))).Boards;
        var night = (MarketModule)cards.Services.GetService(typeof(MarketModule));
        var traders = (Traders)cards.Services.GetService(typeof(Traders));
        var walks = (CachesModule)cards.Services.GetService(typeof(CachesModule));
        const int days = 40;
        var (made, found, all) = (new List<double>(), new List<double>(), new List<double>());
        // What is found differs by some seven coins a day from world to world, so that it takes a dozen of them to tell; four will do for the binders.
        for (var seed = 1; seed <= 12; seed++)
        foreach (var (finds, people, of) in new[] { (false, false, made), (true, false, found), (true, true, all) })
        {
            if (people && seed > 4)
                continue;
            var trader = new Trader(cards, stores, collectors, seed, coins, released, grade, boards, night, finds ? walks : null, people ? traders : null, cards.Services.GetRequiredService<CupDecks>());
            for (var day = 0; day < days; day++)
                trader.Day(day);
            Assert.False(trader.From.ContainsKey("decks"), "somebody lives by taking ready made decks apart");
            of.Add((trader.Worth - coins) / (double)days);
            output.WriteLine($"world {seed}: {coins} coins, {trader.Worth} after {days} days: {of[^1]:0} a day, {trader.Deals} deals; {string.Join(", ", trader.From.Select(x => $"{x.Key} {x.Value}"))} | binders {string.Join(", ", trader.Traded.Select(x => $"{x.Key} {x.Value}"))}");
        }
        output.WriteLine($"{made.Average():0} a day by trade, and {found.Average() - made.Average():0} more of what is found; {all.Average():0} with those who trade out of a binder as well");
        Assert.InRange(made.Average(), 1, 3 * PayModule.For(3, false));
        Assert.InRange(found.Average() - made.Average(), 0, PayModule.For(3, false));
        // People with a binder add next to nothing to that: all of it together stays within the same bounds.
        Assert.InRange(all.Average(), 1, 4 * PayModule.For(3, false));
        Assert.InRange(all.Average() - found.Take(all.Count).Average(), -PayModule.For(3, false) / 2, PayModule.For(3, false) / 2);
    }

    [Theory]
    [InlineData(200, 0, 0)]
    [InlineData(1000, 3, 0)]
    [InlineData(5000, 8, 1)]
    public void The_best_trading_route_is_a_living_but_a_thin_one(int coins, int released, int grade)
    {
        var stores = ((StoresModule)cards.Services.GetService(typeof(StoresModule))).Stores;
        var collectors = (Collectors)cards.Services.GetService(typeof(Collectors));
        var traders = (Traders)cards.Services.GetService(typeof(Traders));
        const int days = 40;
        var made = new List<double>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var trader = new Trader(cards, stores, collectors, seed, coins, released, grade, traders: traders);
            var half = 0;
            for (var day = 0; day < days; day++)
            {
                trader.Day(day);
                if (day == days / 2 - 1)
                    half = trader.Worth;
            }
            made.Add((trader.Worth - coins) / (double)(days * Visits));
            output.WriteLine($"world {seed}: {coins} coins, {half} after {days / 2} days, {trader.Worth} after {days}: {made[^1]:0.0} a visit, {trader.Deals} deals; {string.Join(", ", trader.From.Select(x => $"{x.Key} {x.Value}"))} | binders {string.Join(", ", trader.Traded.Select(x => $"{x.Key} {x.Value}"))}");
            // It doesn't run away with one: the second half brings about what the first did.
            Assert.True(trader.Worth - half < (half - coins) * 2.5 + 400, $"{coins}, {half}, {trader.Worth}");
        }
        // The least of duels pays eighteen, and a card with it. Whoever has more to begin with makes no more of it, as there is only so much to be had.
        Assert.InRange(made.Average(), 2, 9);
        Assert.True(made.Min() > 0, $"{made.Min()}");
    }
}
