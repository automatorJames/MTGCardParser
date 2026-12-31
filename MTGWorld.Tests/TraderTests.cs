using MTGWorld.Server;
using Xunit;
using Xunit.Abstractions;

namespace MTGWorld.Tests;

/// <summary>People with a binder, in the card shops and the halls: cards for cards, with the shrewd and with the easygoing.</summary>
[Collection(WithCards.Name)]
public sealed class TraderTests(Cards cards, ITestOutputHelper output) : IDisposable
{
    readonly List<int> _begun = [];
    readonly Traders _traders = (Traders)cards.Services.GetService(typeof(Traders));

    int Begin()
    {
        var x = cards.Begin(4, 7).Id;
        _begun.Add(x);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    int Give(int id, string name, int wear = 0, bool fake = false) => cards.Store.Together(w => w.Gain(id, new NewCopy(name, "found", "a test", Wear: wear, Fake: fake)));
    IReadOnlyList<Copy> Copies(int id) => cards.Store.Copies(id);
    /// <summary>Somebody of a nature in world 7, in a town of their own.</summary>
    string Who(string nature, string spot = "store", int from = 100) => Enumerable.Range(from, 400).SelectMany(t => Enumerable.Range(1, 4).Select(n => $"{t}/{spot}/{n}")).First(x => _traders.Mind(7, x, 0).Nature.Key == nature);
    /// <summary>Gives the player copies of cards somebody is after that come to at least so much with them, each less than a step.</summary>
    List<int> Lay(int id, TradeMind mind, int counts, int step)
    {
        var given = new List<int>();
        var cardsOut = cards.Market.Values.Where(x => x.Price > 0 && !x.Joke && !Starters.IsFree(x.Name) && cards.Calendar.IsOut(x.Name, 0) && mind.Taste.Likes(cards.Pool.Card(x.Name))).OrderByDescending(x => x.Price).ToList();
        for (var sum = 0; sum < counts;)
        {
            // (Some tastes have nothing as cheap as that: then it is the cheapest there is.)
            var one = cardsOut.FirstOrDefault(x => x.Price * Traders.Liked / 100 <= Math.Max(step, 6)) ?? cardsOut[^1];
            sum += one.Price * Traders.Liked / 100;
            given.Add(Give(id, one.Name));
        }
        return given;
    }

    [Fact]
    public void Everybody_has_a_nature_of_their_own_and_keeps_it()
    {
        var all = Enumerable.Range(1, 60).SelectMany(t => Enumerable.Range(1, 4).SelectMany(n => new[] { $"{t}/store/{n}", $"{t}/hall/{n}" })).ToList();
        var minds = all.ToDictionary(x => x, x => _traders.Mind(7, x, 0));
        foreach (var nature in Traders.Natures)
        {
            var of = minds.Values.Where(x => x.Nature == nature).ToList();
            Assert.InRange(of.Count, all.Count / 5, all.Count / 2);
            Assert.All(of, x => Assert.InRange(x.Share, nature.Least, nature.Most));
        }
        Assert.All(all, x => Assert.Equal((minds[x].Nature, minds[x].Share, minds[x].Taste.Words), (_traders.Mind(7, x, 0).Nature, _traders.Mind(7, x, 0).Share, _traders.Mind(7, x, 0).Taste.Words)));
        Assert.True(all.Count(x => minds[x].Nature != _traders.Mind(8, x, 0).Nature) > all.Count / 4);
        foreach (var x in Traders.Tastes)
            output.WriteLine(x.Words);
        Assert.InRange(Traders.Tastes.Count, 12, Terms.Tastes.Count - 3);
        foreach (var who in new[] { "3/inn/1", "3/store/0", "3/hall/5", "3/store/1/2", "", null, "x/store/1" })
            Assert.Throws<RefusedException>(() => _traders.Mind(7, who, 0));
    }

    [Fact]
    public void Those_in_a_hall_are_after_cards_for_the_deck_they_play()
    {
        for (var chair = 1; chair <= 4; chair++)
        {
            var (who, mind) = (HallPlayers.In(5, chair), _traders.Mind(7, $"5/hall/{chair}", 0));
            output.WriteLine($"{who.Name}: {mind.Taste.Words}");
            Assert.All(who.At(0).Deck.Select(x => cards.Pool.Card(x.Name)).Where(x => x.Colors.Count > 0), x => Assert.True(mind.Taste.Likes(x), x.Name));
        }
    }

    [Fact]
    public void A_binder_stays_the_same_for_the_day_and_has_nothing_they_are_after()
    {
        var id = Begin();
        foreach (var nature in Traders.Natures)
        {
            var who = Who(nature.Key);
            var (mind, x) = (_traders.Mind(7, who, 0), _traders.View(id, who, 3));
            Assert.Equal((nature.Key, false, nature.Patience, 0, Traders.Shown), (x.Nature, x.Done, x.Left, x.Deals, x.Binder.Count));
            Assert.Equal(x.Binder, _traders.View(id, who, 3).Binder);
            Assert.All(x.Binder, c => Assert.False(mind.Taste.Likes(cards.Pool.Card(c.Name)), c.Name));
            Assert.Equal(Traders.Shown, x.Binder.Select(c => c.Name).Distinct().Count());
            Assert.NotEqual(x.Binder, _traders.View(id, who, 4).Binder);
        }
        // Not even for a deck of the very color they are after are there fewer.
        var red = _traders.Draw(new Random(3), Traders.Tastes.First(x => x.Words == "red cards"), 0, new HashSet<string> { "R" });
        Assert.Equal(Traders.Shown, red.Count);
        // No more people of one place trade in a day than there may be.
        _traders.View(id, "99/store/1", 5); _traders.View(id, "99/store/2", 5); _traders.View(id, "99/hall/1", 5); _traders.View(id, "99/store/1", 5);
        Assert.Throws<RefusedException>(() => _traders.View(id, "99/store/3", 5));
    }

    [Fact]
    public void A_trade_is_cards_for_cards_once_a_day_and_never_a_coin()
    {
        var id = Begin();
        foreach (var nature in Traders.Natures)
        {
            var who = Who(nature.Key);
            var (mind, x) = (_traders.Mind(7, who, 0), _traders.View(id, who, 1));
            var want = x.Binder.OrderByDescending(c => c.Worth).First();
            var needs = Traders.Needs(want.Worth, mind.Share);
            // Too little by far is turned down, and so is nothing at all.
            var little = Give(id, "Holy Strength");
            Assert.Throws<RefusedException>(() => _traders.Offer(id, who, new([want.Id], [], "Ann")));
            Assert.Throws<RefusedException>(() => _traders.Offer(id, who, new([], [little], "Ann")));
            Assert.Throws<RefusedException>(() => _traders.Offer(id, who, new([77], [little], "Ann")));
            Assert.Throws<RefusedException>(() => _traders.Offer(id, who, new([want.Id], [Give(id, "Holy Strength", fake: true)], "Ann")));
            Assert.Equal(nature.Patience, _traders.View(id, who, 1).Left);
            var given = Lay(id, mind, needs, Math.Max(8, needs / 2));
            var (before, coins) = (Copies(id).Count, cards.Game.Now(id).Coins);
            var done = _traders.Offer(id, who, new([want.Id], given, "Ann the Baker"));
            if (done.Said == "much")
                done = _traders.Offer(id, who, new([want.Id], given = [.. given.Where(g => g != done.Drop)], "Ann the Baker"));
            Assert.Equal("deal", done.Said);
            Assert.Equal((coins, before - given.Count + 1), (done.Player.Coins, Copies(id).Count));
            var got = Copies(id).Single(c => c.Id == done.Got.Single());
            Assert.Equal((want.Name, want.Set, want.Foil, want.Wear, "swapped", "Ann the Baker"), (got.Name, got.Set, got.Foil, got.Wear, got.How, got.From));
            Assert.DoesNotContain(Copies(id), c => given.Contains(c.Id));
            Assert.Equal((true, 1, Traders.Shown - 1), (done.Trader.Done, done.Trader.Deals, done.Trader.Binder.Count));
            Assert.Throws<RefusedException>(() => _traders.Offer(id, who, new([done.Trader.Binder[0].Id], [little], "Ann")));
            Assert.Equal((false, 1), (_traders.View(id, who, 2).Done, _traders.View(id, who, 2).Deals));
        }
    }

    [Fact]
    public void The_shrewd_want_more_than_the_easygoing_and_have_less_patience()
    {
        var id = Begin();
        foreach (var nature in Traders.Natures)
        {
            var who = Who(nature.Key, "hall");
            var x = _traders.View(id, who, 1);
            var junk = Give(id, "Holy Strength", 95);
            var dear = x.Binder.MaxBy(c => c.Worth);
            for (var n = 1; n <= nature.Patience; n++)
            {
                var a = _traders.Offer(id, who, new([dear.Id], [junk], "Bo"));
                Assert.Equal((n == nature.Patience ? "gone" : "far", nature.Patience - n, n == nature.Patience), (a.Said, a.Trader.Left, a.Trader.Done));
                Assert.Null(a.Trader.Pitch);
            }
            Assert.Throws<RefusedException>(() => _traders.Offer(id, who, new([dear.Id], [junk], "Bo")));
            Assert.Contains(Copies(id), c => c.Id == junk);
        }
        // For the same card worth a hundred, whoever is easygoing takes less than it is worth, and whoever is shrewd never does.
        int Needs(string nature) => Traders.Needs(100, _traders.Mind(7, Who(nature), 0).Share);
        Assert.True(Needs("loose") < 100 && Needs("shrewd") > 110 && Needs("fair") is >= 99 and <= 105);
    }

    [Fact]
    public void What_is_nearly_enough_is_told_with_the_card_that_would_make_it_so()
    {
        var id = Begin();
        var near = 0;
        foreach (var (nature, n) in Traders.Natures.SelectMany(x => Enumerable.Range(0, 9).Select(n => (x, n))))
        {
            var who = Who(nature.Key, from: 100 + n * 25);
            var (mind, x) = (_traders.Mind(7, who, 0), _traders.View(id, who, 1));
            var want = x.Binder.MaxBy(c => c.Worth);
            var needs = Traders.Needs(want.Worth, mind.Share);
            var all = Lay(id, mind, needs * 2, Math.Max(8, needs * 2 / 3));
            var counts = Copies(id).Where(c => all.Contains(c.Id)).ToDictionary(c => c.Id, c => _traders.Counts(mind.Taste, c));
            // What they have is so cheap that any one card would do.
            if (all.All(c => counts[c] >= needs))
                continue;
            var short_ = all.Where(c => counts[c] < needs).MaxBy(c => counts[c]);
            var a = _traders.Offer(id, who, new([want.Id], [short_], "Cy"));
            Assert.Equal(Traders.Weigh(counts[short_], needs), a.Said);
            Assert.Equal(a.Said == "far", a.Add is null);
            if (a.Add is null)
                continue;
            near++;
            var b = _traders.Offer(id, who, new([want.Id], [short_, a.Add.Value], "Cy"));
            Assert.True(b.Said is "deal" or "much", b.Said);
            output.WriteLine($"{nature.Key}: {want.Name} at {want.Worth} needs {needs}; {counts[short_]} was {a.Said}");
        }
        Assert.True(near >= 5, $"{near}");
    }

    [Fact]
    public void Whoever_isnt_shrewd_gives_back_what_is_too_much()
    {
        var id = Begin();
        foreach (var nature in Traders.Natures)
        {
            var who = Who(nature.Key);
            var x = _traders.View(id, who, 1);
            var cheap = x.Binder.MinBy(c => c.Worth);
            int[] given = [Give(id, "Shivan Dragon"), Give(id, "Serra Angel")];
            var a = _traders.Offer(id, who, new([cheap.Id], given, "Di"));
            Assert.Equal(nature.Key == "shrewd" ? "deal" : "much", a.Said);
            if (nature.Key == "shrewd")
                continue;
            Assert.Contains(a.Drop.Value, given);
            Assert.Equal(nature.Patience, a.Trader.Left);
            Assert.Equal("deal", _traders.Offer(id, who, new([cheap.Id], [.. given.Where(c => c != a.Drop)], "Di")).Said);
        }
    }

    [Fact]
    public void What_they_suggest_themselves_they_agree_to_and_the_shrewd_ask_too_much()
    {
        var id = Begin();
        var made = new Dictionary<string, List<double>>();
        for (var day = 1; day <= 6; day++)
            foreach (var nature in Traders.Natures)
            {
                var who = Who(nature.Key, day % 2 == 0 ? "hall" : "store", 100 + day * 20);
                var mind = _traders.Mind(7, who, 0);
                Lay(id, mind, 200, 70); Lay(id, mind, 60, 20);
                var x = _traders.View(id, who, day);
                if (x.Pitch is not { } pitch)
                    continue;
                var (theirs, yours) = (x.Binder.Where(c => pitch.Theirs.Contains(c.Id)).Sum(c => c.Worth), Copies(id).Where(c => pitch.Yours.Contains(c.Id)).Sum(cards.Market.Worth));
                (made.TryGetValue(nature.Key, out var list) ? list : made[nature.Key] = []).Add((double)yours / theirs);
                Assert.All(pitch.Yours, c => Assert.Contains(c, x.Wanted));
                var a = _traders.Offer(id, who, new(pitch.Theirs, pitch.Yours, "Ed"));
                Assert.True(a.Said is "deal" or "much", $"{nature.Key}: {a.Said}");
            }
        foreach (var (nature, list) in made)
            output.WriteLine($"{nature}: {string.Join(", ", list.Select(x => x.ToString("0.00")))}");
        Assert.Equal(3, made.Count);
        Assert.True(made["shrewd"].Average() > made["fair"].Average() && made["fair"].Average() > made["loose"].Average());
    }

    [Fact]
    public void A_trade_is_no_way_round_the_keeper_and_never_takes_what_the_deck_needs()
    {
        var id = Begin();
        var who = Who("loose");
        var x = _traders.View(id, who, 1);
        var ware = Give(id, "Shivan Dragon");
        cards.Store.Together(w => { Receipts.Write(w, id, ware, 11, 40); return true; });
        var two = x.Binder.OrderBy(c => c.Worth).Take(2).ToList();
        var a = _traders.Offer(id, who, new([.. two.Select(c => c.Id)], [ware], "Flo"));
        Assert.Equal(("deal", 2), (a.Said, a.Got.Count));
        var paid = cards.Store.Together(w => Receipts.Of(w, id, 11));
        Assert.InRange(a.Got.Sum(c => paid[c]), 40, 41);
        var needed = cards.Game.Now(id).Decks[0].Main.First(c => !Starters.IsFree(c.Name) && Copies(id).Count(o => o.Name == c.Name) == c.Count).Name;
        var other = Who("fair");
        var y = _traders.View(id, other, 1);
        Assert.Contains("deck", Assert.Throws<RefusedException>(() => _traders.Offer(id, other, new([y.Binder[0].Id], [Copies(id).First(c => c.Name == needed).Id], "Flo"))).Message);
    }
}
