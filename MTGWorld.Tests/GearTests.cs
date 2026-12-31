using MTGDuel.Server;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;
using MTGWorld.Server;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Equipment as far as it is the server's: what there is, how it is come by, and what it does to duels, dungeons, pay and prices.</summary>
[Collection(WithCards.Name)]
public sealed class GearTests : IDisposable
{
    readonly Cards _cards;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-gear", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    readonly MatchRegistry _matches;
    readonly Duels _duels;
    readonly DungeonModule _dungeons;
    readonly GearModule _gear;

    public GearTests(Cards cards)
    {
        _cards = cards;
        _matches = new MatchRegistry(new(cards.Decks), new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 }, new NoHub(), new EngineInfo("test"), null);
        _duels = new Duels(cards.Game, cards.Store, _matches);
        _dungeons = cards.Services.GetRequiredService<DungeonModule>();
        _gear = cards.Services.GetRequiredService<GearModule>();
    }

    public void Dispose()
    {
        foreach (var match in _matches.All.ToList())
            _matches.Discard(match.Id);
        foreach (var id in _begun)
            _cards.Store.End(id);
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
        }
    }

    int Begin(int color = 4)
    {
        var x = _cards.Begin(color, 7).Id;
        _begun.Add(x);
        return x;
    }

    /// <summary>The player has these, and wears nothing else.</summary>
    void Wear(int player, params string[] names)
    {
        var keys = names.Select(n => Gear.All.First(x => x.Name == n)).ToList();
        _cards.Store.Together(w => { foreach (var x in keys) GearModule.Give(w, player, x, "found", "a test"); });
        _gear.Wear(player, new([.. keys.Select(x => x.Key)]));
    }

    Does On(int player) => _cards.Store.Together(w => Gear.On(w, player));
    int Coins(int player) => _cards.Store.Player(player).Coins;
    string[] Owned(int player) => [.. _gear.Owned(player).Select(x => x.Key)];
    static Challenge Lions(string place = null) => new("Savannah Lions", "Savannah Lions", 1, 20, Place: place);

    [Fact]
    public void Everything_there_is_does_something_that_can_be_done()
    {
        Assert.Equal(Gear.All.Count, Gear.All.Select(x => x.Key).Distinct().Count());
        Assert.Equal([0, 1, 2, 3, 4], Gear.All.Where(x => x.Start is not null).Select(x => x.Start.Value).Order());
        Assert.All(Gear.All.Where(x => x.Start is not null), x => Assert.Equal(1, x.Tier));
        Assert.All(Gear.All, x =>
        {
            Assert.InRange(x.Tier, 1, 4);
            Assert.True(x.Price > 0 && x.Says is { Length: > 5 }, x.Name);
            // It is called after a card there is, and what is in play is a card that can be played.
            Assert.True(_cards.Pool.Card(x.Name) is not null, x.Name);
            Assert.All(x.Does.Play ?? [], p => Assert.NotNull(_cards.Decks.Definition(p)));
            // Nothing that is in play from the start can be equipped with, or turns creatures or lands into something else for next to nothing: that wins by itself.
            Assert.All(x.Does.Play ?? [], p => Assert.DoesNotContain("Equipment", _cards.Pool.Card(p).TypeLine));
            Assert.DoesNotContain("Zuran Orb", x.Does.Play ?? []);
            Assert.Equal(x.Does.Rules, _cards.Decks.Worn(x.Name) is not null);
        });
        foreach (var tier in new[] { 1, 2, 3 })
            Assert.True(Gear.All.Where(x => x.Tier == tier).Max(x => x.Price) < Gear.All.Where(x => x.Tier == tier + 1).Min(x => x.Price));
    }

    [Fact]
    public void Each_color_begins_with_its_own_and_wears_it_and_never_gets_it_twice()
    {
        for (var color = 0; color < 5; color++)
        {
            var x = Begin(color);
            var one = Assert.Single(_gear.Owned(x));
            Assert.Equal((color, (int?)0, "starter"), (Gear.Of(one.Key).Start.Value, one.Slot, one.How));
        }
        var last = _begun[^1];
        var had = Coins(last);
        _gear.Sell(last, new("wooden-sphere", 0));
        Assert.Equal(had + Gear.Of("wooden-sphere").Fetches, Coins(last));
        Assert.Empty(Owned(last));
        Assert.Throws<RefusedException>(() => _gear.Sell(last, new("wooden-sphere", 0)));
    }

    [Fact]
    public void The_vendor_sells_what_is_out_once_and_the_stock_changes()
    {
        var x = Begin();
        var stock = GearModule.Stock(x, 3, 0, DateTime.UtcNow);
        Assert.Equal(GearModule.Wares, stock.Distinct().Count());
        var one = stock.First(g => !Owned(x).Contains(g.Key));
        _cards.Store.Together(w => w.Coins(x, one.Price - Coins(x)));
        Assert.Throws<RefusedException>(() => _gear.Buy(x, new(Gear.All.First(g => !stock.Contains(g)).Key, 3)));
        _gear.Buy(x, new(one.Key, 3));
        Assert.Equal(0, Coins(x));
        Assert.Contains(one.Key, Owned(x));
        _cards.Store.Together(w => w.Coins(x, 5000));
        Assert.Throws<RefusedException>(() => _gear.Buy(x, new(one.Key, 3)));
        Assert.Equal(5000, Coins(x));
        var days = Enumerable.Range(0, 400).Select(i => GearModule.Stock(5, 3, 0, DateTime.UnixEpoch.AddHours(i))).ToList();
        // No wonders before some sets are out, and few of them then.
        Assert.DoesNotContain(days.SelectMany(s => s), g => g.Tier == 4);
        Assert.InRange(Enumerable.Range(0, 400).SelectMany(i => GearModule.Stock(5, 3, 5, DateTime.UnixEpoch.AddHours(i))).Count(g => g.Tier == 4), 10, 120);
        Assert.True(days.SelectMany(s => s).Distinct().Count() > 60);
    }

    [Fact]
    public void Two_can_be_worn_and_only_what_one_has_and_not_during_a_duel()
    {
        var x = Begin();
        Assert.Throws<RefusedException>(() => _gear.Wear(x, new(["sol-ring"])));
        Assert.Throws<RefusedException>(() => _gear.Wear(x, new(["wooden-sphere", "wooden-sphere"])));
        Wear(x, "Amulet of Kroog", "Champion's Helm");
        Assert.Equal(5, On(x).Life);
        _gear.Wear(x, new([null, "champions-helm", "amulet-of-kroog"]));
        Assert.Equal(3, On(x).Life);
        var duel = _duels.Begin(x, Lions());
        Assert.Throws<RefusedException>(() => _gear.Wear(x, new([])));
        Assert.Throws<RefusedException>(() => _gear.Sell(x, new("champions-helm", 0)));
        _duels.Leave(x, duel.Id);
        _gear.Wear(x, new([]));
        Assert.Equal(0, On(x).Life);
    }

    [Fact]
    public void A_duel_on_the_road_begins_with_what_is_worn()
    {
        var x = Begin();
        var bare = _duels.Begin(x, Lions());
        _duels.Leave(x, bare.Id);
        Wear(x, "Gilded Lotus", "Sol Ring");
        var one = _duels.Begin(x, Lions());
        Assert.Equal((bare.You.Life, bare.You.Lands + 1, "Sol Ring"), (one.You.Life, one.You.Lands, string.Join(",", one.You.InPlay)));
        Assert.Null(one.You.Worn);
        _duels.Leave(x, one.Id);
        Wear(x, "Hematite Talisman", "Leonin Scimitar");
        var two = _duels.Begin(x, Lions());
        Assert.Equal((bare.You.Life, bare.Them.Life - 1, "Hematite Talisman"), (two.You.Life, two.Them.Life, string.Join(",", two.You.Worn)));
        // Taken up again it is the same.
        Assert.Equal(["Hematite Talisman"], _duels.Current(x).You.Worn);
        Assert.Equal(["Hematite Talisman"], _matches.Get(two.Match).Setup.Seats[0].Ahead.Worn);
        _duels.Leave(x, two.Id);
    }

    [Fact]
    public void In_town_and_against_a_guardian_it_does_nothing()
    {
        Assert.True(Gear.Works(Balance.Road, "dungeon/3/2"));
        Assert.True(Gear.Works(Balance.Night, null));
        Assert.False(Gear.Works(Balance.Guardian, "keep/3"));
        Assert.False(Gear.Works(Balance.Road, "hall/3/1/2"));
        var x = Begin();
        Wear(x, "Champion's Helm", "Mirari");
        var who = HallPlayers.All.First(h => h.Name is not null).Name;
        var duel = _duels.Begin(x, _cards.Store.Met(x, new Challenge(who, "Somebody", 1, 16, Place: "hall/3/1/0")));
        Assert.Equal((Balance.RoadLife, null, null), (duel.You.Life, duel.You.Worn, duel.Rolls));
        _duels.Leave(x, duel.Id);
    }

    [Fact]
    public void A_stake_is_drawn_anew_as_often_as_what_is_worn_allows()
    {
        var x = Begin();
        Wear(x, "Jester's Cap", "Crystal Rod");
        var duel = _duels.Begin(x, Lions());
        Assert.Equal(new RollsView(1, 2), duel.Rolls);
        var (yours, theirs) = (duel.Yours, duel.Theirs);
        var mine = _duels.Reroll(x, duel.Id, new(false));
        Assert.NotEqual(yours, mine.Yours);
        Assert.Equal((theirs, new RollsView(0, 2)), (mine.Theirs, mine.Rolls));
        Assert.Equal(mine.Yours, _cards.Store.Copies(x).First(c => c.Id == mine.Copy).Name);
        Assert.Throws<RefusedException>(() => _duels.Reroll(x, duel.Id, new(false)));
        for (var left = 1; left >= 0; left--)
        {
            var rolled = _duels.Reroll(x, duel.Id, new(true));
            Assert.NotEqual(theirs, rolled.Theirs);
            Assert.Contains(Rivals.At("Savannah Lions", 0).Deck, c => c.Name == rolled.Theirs);
            Assert.Equal(left, rolled.Rolls?.Theirs ?? 0);
            theirs = rolled.Theirs;
        }
        Assert.Throws<RefusedException>(() => _duels.Reroll(x, duel.Id, new(true)));
        // That is what is played for now.
        _cards.Store.Settle(x, duel.Id, true);
        Assert.Contains(_cards.Store.Copies(x), c => c.Name == theirs && c.How == "won");
        _duels.Leave(x, duel.Id);
        Assert.Throws<RefusedException>(() => _duels.Reroll(x, duel.Id, new(true)));
    }

    [Fact]
    public void What_is_lost_is_kept_now_and_then()
    {
        var x = Begin();
        Wear(x, "Nim Deathmantle", "Throne of Bone");
        Assert.Equal(45, On(x).Keep);
        var kept = 0;
        for (var i = 0; i < 60; i++)
        {
            var card = _cards.Store.Copies(x).First();
            var ante = _cards.Store.Stake(x, "Savannah Lions", card.Name, "Plains", null, new Staked([card.Id], card.Id, null, null, "the Savannah Lions", 1, null, Kind: Balance.Road));
            var before = _cards.Store.Copies(x).Count;
            _cards.Store.Settle(x, ante, false);
            kept += _cards.Store.Copies(x).Count == before ? 1 : 0;
            if (_cards.Store.Copies(x).Count < 10)
                _cards.Store.Together(w => { for (var n = 0; n < 40; n++) w.Gain(x, new NewCopy("Grizzly Bears", "found")); });
        }
        Assert.InRange(kept, 10, 45);
        Assert.Equal(kept, _cards.Ledger.Count(x, "kept"));
    }

    [Fact]
    public void A_won_duel_and_a_way_out_of_one_cost_and_pay_by_what_is_worn()
    {
        var x = Begin();
        Wear(x, "Iron Star", "Mirror Shield");
        var before = Coins(x);
        _cards.Store.Together(w => w.Deed(x, "duel", "Savannah Lions", 1, new { won = true, foe = "the Savannah Lions", strength = 1, kind = Balance.Road }));
        var strength = BountyBook.Book.Of("Savannah Lions").Strength;
        Assert.Equal(before + PayModule.For(strength, true) * 110 / 100, Coins(x));
        var duel = _duels.Begin(x, Lions());
        Assert.Equal(PayOff.Price(strength, 0) * 60 / 100, duel.PayOff.Price);
        _duels.BuyOff(x, duel.Id);
    }

    [Fact]
    public void Shops_ask_less_and_give_more_but_four_for_three_never_pays()
    {
        var x = Begin();
        Wear(x, "Trading Post", "Thieves' Tools");
        Assert.Equal((8, 14), (On(x).Buy, On(x).Sell));
        for (var worth = 1; worth < 3000; worth = worth * 5 / 4 + 1)
        {
            foreach (var well in new[] { false, true })
                Assert.InRange(Gear.Sells(Terms.Gives(worth, well), worth, 30), Terms.Gives(worth, well), Math.Max(1, worth * Terms.Best / 100));
            for (var percent = Terms.Least; percent <= Terms.Most; percent += 5)
            {
                var asks = Gear.Asks(new Terms(0, percent, null).Asks(worth), worth, 30);
                Assert.True(asks * 3 > 4 * (worth * Terms.Best / 100), $"{worth} at {percent}: {asks}");
            }
        }
        // A plain shop says so and takes it.
        var shop = _cards.Game.Shop(x, 900, 0);
        var ware = shop.Cards.OrderByDescending(c => c.Price).First();
        _cards.Store.Together(w => w.Coins(x, 5000));
        var worthOf = _cards.Market.Worth(ware.Name, ware.Wear, ware.Foil);
        Assert.Equal(Gear.Asks(worthOf, worthOf, 8), ware.Price);
        _cards.Game.Buy(x, 900, new Deal(ware.Name, 1, ware.Price, ware.Id));
        var copy = _cards.Store.Copies(x).First(c => c.Name == ware.Name);
        var gives = Gear.Sells(Market.Gives(_cards.Market.Worth(copy)), _cards.Market.Worth(copy), 14);
        Assert.True(gives >= Market.Gives(_cards.Market.Worth(copy)));
        _cards.Game.Sell(x, 900, new Deal(ware.Name, 1, gives, Copies: [copy.Id]));
    }

    [Fact]
    public void In_a_dungeon_there_is_more_life_a_flask_and_a_change_of_clothes_heals_nobody()
    {
        var x = Begin();
        var crypt = new DungeonDoor("dungeon/3", "crypt", 3, 0);
        Wear(x, "Kite Shield", "Elixir of Immortality");
        DungeonRunView Run() => ((DungeonPart)_dungeons.View(x)).Run;
        Assert.Equal(Dungeons.Life(crypt) + 4, _dungeons.Look(x, crypt).Life);
        _dungeons.Enter(x, crypt);
        Assert.Equal((Dungeons.Life(crypt) + 4, 1), (Run().Life, Run().Flasks));
        Assert.Throws<RefusedException>(() => _dungeons.Flask(x));
        _cards.Store.Together(w => w.Execute("update WorldDungeonRun set Life = 5 where PlayerId = @x", new { x }));
        _dungeons.Flask(x);
        Assert.Equal((5 + Dungeons.Draught, 0, false), (Run().Life, Run().Flasks, Run().Drunk));
        Assert.Throws<RefusedException>(() => _dungeons.Flask(x));
        _dungeons.Enter(x, crypt);
        Assert.Equal(1, Run().Flasks);
        _gear.Wear(x, new([]));
        Assert.Equal((Dungeons.Life(crypt), Dungeons.Life(crypt)), (Run().Life, Run().Most));
        _gear.Wear(x, new(["kite-shield"]));
        Assert.Equal((Dungeons.Life(crypt), Dungeons.Life(crypt) + 4), (Run().Life, Run().Most));
        _dungeons.Leave(x);
    }

    [Fact]
    public void Robbers_come_away_from_a_bag_of_holding_with_nothing()
    {
        var x = Begin();
        Wear(x, "Bag of Holding");
        var had = Coins(x);
        var night = _cards.Services.GetRequiredService<NightModule>();
        for (var i = 0; i < 10; i++)
            Assert.Null(night.Rob(x, "hush", "coins").Loot);
        Assert.Equal(had, Coins(x));
    }

    [Fact]
    public void It_is_found_now_and_then_and_never_the_same_twice()
    {
        var chance = new Random(5);
        var x = Begin();
        Deed Did(string kind, string subject, object detail) => new(x, kind, subject, 1, System.Text.Json.JsonSerializer.SerializeToElement(detail, WorldStore.Json), DateTime.UtcNow);
        void Do(Deed deed) => _cards.Store.Together(w => _gear.With(w, deed, chance));
        var won = Did("duel", "Savannah Lions", new { won = true, foe = "the Savannah Lions", kind = Balance.Road });
        for (var i = 0; i < 200; i++)
            Do(won);
        Assert.InRange(Owned(x).Length, 3, 20);
        Assert.DoesNotContain(Owned(x), k => Gear.Of(k).Tier == 4);
        var before = Owned(x).Length;
        foreach (var nothing in new[] { Did("duel", "Savannah Lions", new { won = false }), Did("duel", "Savannah Lions", new { won = true, place = "hall/3/1/2" }), Did("found", "Plains", new { coins = 3 }), Did("sold", "Plains", new { }) })
            Assert.Null(GearModule.Odds(nothing));
        // A guardian has one of the best, surely.
        Do(Did("guardian", "ossric", new { foe = "Ossric" }));
        Assert.Equal(before + 1, Owned(x).Length);
        Assert.InRange(Gear.Of(_gear.Owned(x)[^1].Key).Tier, 3, 4);
        // And who has everything finds no more.
        for (var i = 0; i < Gear.All.Count + 5; i++)
            Do(Did("dungeon", "foundry", new { castle = true }));
        Assert.Equal(Gear.All.Count, Owned(x).Length);
    }
}
