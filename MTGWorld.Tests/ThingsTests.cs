using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Swag, salt, fakes and the judge, and the smith who puts things right.</summary>
[Collection(WithCards.Name)]
public sealed class ThingsTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    WorldGame Game => cards.Game;
    WorldStore Store => cards.Store;
    Things Things => cards.Services.GetRequiredService<Things>();

    PlayerView Begin(int color = 4)
    {
        var x = Game.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(Store.End(id));
    }

    int Give(int player, string name, bool fake = false, string flaw = null) => Store.Together(w => w.Gain(player, new NewCopy(name, "found", Fake: fake, Flaw: flaw)));
    void Set(int player, string to) { using var db = Store.Open(); db.Execute($"update WorldCopy set {to} where PlayerId = {player}"); }
    void Coins(int player, int coins) { using var db = Store.Open(); db.Execute($"update WorldPlayer set Coins = {coins} where PlayerId = {player}"); }
    static ThingsView Part(PlayerView x) => (ThingsView)x.Parts["things"];
    static Pile Of(PlayerView x, string name) => x.Cards.Single(c => c.Name == name);

    /// <summary>A duel with the deck one carries, over or being played.</summary>
    int Duel(int player, string rival, bool? won = null)
    {
        var ante = Store.Stake(player, rival, "Forest", "Forest", $"no-{Guid.NewGuid():N}"[..20], new Staked([.. Game.Carried(player).Copies.Select(c => c.Id)], null, null, null, Duels.Called(rival), 3, null));
        if (won is { } over)
            Store.Settle(player, ante, over);
        return ante;
    }

    /// <summary>Chance that always comes out the same.</summary>
    sealed class Fixed(double at) : Random
    {
        public override double NextDouble() => at;
        public override int Next(int most) => (int)(at * most);
        public override int Next(int least, int most) => least + (int)(at * (most - least));
    }

    [Fact]
    public void Everyone_with_a_temper_plays_and_nobody_has_two()
    {
        Assert.All(Tempers.Salty.Concat(Tempers.Sharp), name => Assert.True(Rivals.Of(name) is not null, name));
        Assert.Empty(Tempers.Salty.Intersect(Tempers.Sharp));
        Assert.Equal(["crease", "ring", "scorch", "bite"], new[] { "Uncle Istvan", "Prodigal Sorcerer", "Goblin King", "Uktabi Orangutan" }.Select(x => Tempers.Mark(Rivals.Of(x))));
        Assert.All(Swag.Theirs.Values.SelectMany(x => x), x => Assert.Equal(Swag.Guardian, Swag.Of(x)?.From));
        Assert.Equal(Swag.All.Count(x => x.Kind == "sleeves") + 4, Condition.Sleeves.Length);
        // The more they cost, the longer they last and the less they let through.
        var painted = Condition.Sleeves.Skip(1).OrderBy(x => x.Price).ToList();
        Assert.All(painted.Zip(painted.Skip(1)).Where(x => x.First.Price >= 60), x => Assert.True(x.Second.Wear <= x.First.Wear));
    }

    [Fact]
    public void Swag_is_bought_once_in_a_shop_and_sleeves_as_often_as_one_likes()
    {
        var x = Begin();
        Assert.Throws<RefusedException>(() => Things.Buy(x.Id, 3, "matMulligan"));
        Game.Shop(x.Id, 3, 0);
        var now = Things.Buy(x.Id, 3, "matMulligan");
        Assert.Equal(Starters.Coins - 60, now.Coins);
        Assert.Equal(("matMulligan", "mats", 1), Part(now).Swag.Select(s => (s.Key, s.Kind, s.Count)).Single());
        Assert.Contains("already", Assert.Throws<RefusedException>(() => Things.Buy(x.Id, 3, "matMulligan")).Message);
        Assert.Contains("for sale", Assert.Throws<RefusedException>(() => Things.Buy(x.Id, 3, "matMoon")).Message);
        Assert.Contains("coins", Assert.Throws<RefusedException>(() => Things.Buy(x.Id, 3, "matRug")).Message);
        Things.Buy(x.Id, 3, "slvLinen");
        now = Things.PutOn(x.Id, "slvLinen");
        var kind = Array.FindIndex(Condition.Sleeves, s => s.Key == "slvLinen");
        Assert.All(Game.Carried(x.Id).Copies, c => Assert.Equal((kind, 90), (c.Sleeve, c.SleeveLeft)));
        Assert.DoesNotContain(Part(now).Swag, s => s.Key == "slvLinen");
        Assert.Throws<RefusedException>(() => Things.PutOn(x.Id, "slvLinen"));
        // Penny sleeves don't take the place of good linen; a plain color may, if one likes the color.
        Assert.Throws<RefusedException>(() => Game.Sleeve(x.Id, 3, new Sleeving(1)));
        Assert.Throws<RefusedException>(() => Game.Sleeve(x.Id, 3, new Sleeving(Array.FindIndex(Condition.Sleeves, s => s.Key == "slvLace"))));
        Game.Sleeve(x.Id, 3, new Sleeving(Array.FindIndex(Condition.Sleeves, s => s.Key == "slvRoot")));
        Assert.Equal("Rootwood Green", Condition.Sleeves[Game.Carried(x.Id).Copies[0].Sleeve].Name);
    }

    [Fact]
    public void A_set_that_comes_out_brings_a_piece_of_swag_and_a_guardian_gives_what_is_theirs()
    {
        var x = Begin();
        var now = Game.Release(x.Id);
        Assert.Equal(Swag.Set, Swag.Of(Part(Game.Now(x.Id)).Swag.Single().Key).From);
        cards.Ledger.Add(x.Id, "guardian", "nana");
        cards.Ledger.Add(x.Id, "guardian", "nana");
        Assert.Equal(["matKnit", "slvScarf"], Part(Game.Now(x.Id)).Swag.Select(s => s.Key).Where(k => Swag.Of(k).From != Swag.Set).Order());
        // Two of them are also what it takes for the next set, which brings its own.
        Assert.Equal(2, Part(Game.Now(x.Id)).Swag.Count(s => Swag.Of(s.Key).From == Swag.Set));
        var got = Enumerable.Range(0, 9).Select(_ => Store.Together(w => Things.Prize(w, x.Id, Swag.Bounty))).ToList();
        Assert.Equal(Swag.All.Count(s => s.From == Swag.Bounty), got.Count(s => s is not null));
    }

    [Fact]
    public void A_salty_one_marks_a_card_that_has_no_sleeve_and_tears_the_sleeve_of_one_that_has()
    {
        var x = Begin();
        Set(x.Id, "Wear = 0");
        Duel(x.Id, "Craw Wurm", true);
        Assert.Null(Things.Sulk(x.Id, "Craw Wurm", "the Craw Wurm", true, new Fixed(0)));
        Duel(x.Id, "Goblin King", true);
        Set(x.Id, "Wear = 0, Sleeve = 0");
        using (var db = Store.Open())
            db.Execute($"delete WorldDeed where PlayerId = {x.Id} and Kind = 'salt'; delete WorldScar where PlayerId = {x.Id}");
        Assert.Null(Things.Sulk(x.Id, "Goblin King", "the Goblin King", true, new Fixed(0.9)));
        var salt = Things.Sulk(x.Id, "Goblin King", "the Goblin King", true, new Fixed(0));
        var now = Game.Now(x.Id);
        var copy = Of(now, salt.Card).Copies.Single(c => c.Id == salt.Copy);
        Assert.Equal((Tempers.Least, "scorch", false), (copy.Wear, salt.Mark, salt.Sleeved));
        // The first time it is one that will be missed least.
        Assert.Equal(Game.Carried(x.Id).Copies.Min(c => cards.Market.Of(c.Name).Price), cards.Market.Of(salt.Card).Price);
        Assert.Equal((salt.Copy, "scorch", "the Goblin King"), Part(now).Scars.Select(s => (s.Copy, s.Kind, s.By)).Single());
        Assert.Equal(salt.At, Part(now).Salt.At);
        Set(x.Id, "Wear = 0, Sleeve = 1, SleeveLeft = 9");
        salt = Things.Sulk(x.Id, "Goblin King", "the Goblin King", false, new Fixed(0));
        copy = Of(Game.Now(x.Id), salt.Card).Copies.Single(c => c.Id == salt.Copy);
        Assert.Equal((true, 0, 0), (salt.Sleeved, copy.Wear, copy.Sleeve));
        Assert.Single(Part(Game.Now(x.Id)).Scars);
    }

    [Fact]
    public void A_fake_is_never_called_one_and_a_shop_knows_it_all_the_same()
    {
        var x = Begin();
        var id = Give(x.Id, "Shivan Dragon", true, "mustache:1");
        var some = Give(x.Id, "Shivan Dragon", true);
        var now = Game.Open(x.Id);
        var copy = Of(now, "Shivan Dragon").Copies.Single(c => c.Id == id);
        Assert.Equal((cards.Market.Of("Shivan Dragon").Price, "mustache:1"), (copy.Worth, copy.Flaw));
        Assert.Contains(Of(now, "Shivan Dragon").Copies.Single(c => c.Id == some).Flaw.Split(':')[0], Fakes.Kinds);
        Assert.Equal(now.Worth, now.Cards.SelectMany(c => c.Copies).Sum(c => c.Worth));
        Assert.DoesNotContain("fake", JsonSerializer.Serialize(now, WorldStore.Json), StringComparison.OrdinalIgnoreCase);
        Assert.All(now.Cards.Where(c => c.Name != "Shivan Dragon").SelectMany(c => c.Copies), c => Assert.Null(c.Flaw));
        Game.Shop(x.Id, 3, 0);
        Assert.Contains("a fake", Assert.Throws<RefusedException>(() => Game.Sell(x.Id, 3, new Deal("Shivan Dragon", 1, Market.Gives(copy.Worth), Copies: [id]))).Message);
    }

    [Fact]
    public void The_judge_comes_once_a_fake_that_was_noticed_is_on_the_table()
    {
        var x = Begin();
        Store.Together(w => w.Execute("update WorldCopy set Fake = 1, Flaw = 'typo:0' where PlayerId = @Id and Name = 'Grizzly Bears'", new { x.Id }));
        // Someone who doesn't look, or doesn't notice, sees nothing, however often one asks.
        var blind = Duel(x.Id, "Goblin King");
        Assert.Null(Things.Watch(x.Id, blind, new Fixed(0), (_, _) => true));
        Store.Void(blind);
        var lucky = Duel(x.Id, "Serra Angel");
        Assert.Null(Things.Watch(x.Id, lucky, new Fixed(0.5), (_, _) => true));
        Assert.Null(Things.Watch(x.Id, lucky, new Fixed(0), (_, _) => true));
        Store.Void(lucky);
        var ante = Duel(x.Id, "Serra Angel");
        var had = Of(Game.Now(x.Id), "Grizzly Bears").Count;
        Assert.Null(Things.Watch(x.Id, ante, new Fixed(0), (_, _) => false));
        Assert.Null(Store.Ante(x.Id, ante).Won);
        var judged = Things.Watch(x.Id, ante, new Fixed(0.9), (_, card) => card == "Grizzly Bears");
        Assert.Equal(("Grizzly Bears", "typo:0", "The Serra Angel"), (judged.Card, judged.Flaw, judged.Foe));
        var now = Game.Now(x.Id);
        Assert.Equal((had - 1, false, Starters.Coins - judged.Fine), (Of(now, "Grizzly Bears").Count, Store.Ante(x.Id, ante).Won, now.Coins));
        Assert.True(judged.Fine >= 15);
        // Asked again, he says the same and takes no more.
        Assert.Equal(judged, Things.Watch(x.Id, ante, new Fixed(0), (_, _) => true));
        Assert.Equal(now.Coins, Game.Now(x.Id).Coins);
        Assert.Equal((5, 0), (Fakes.Fine(9000, 5), Fakes.Fine(100, 0)));
    }

    [Fact]
    public void The_smith_presses_a_card_flat_for_more_than_it_gains_and_takes_the_marks_out()
    {
        var x = Begin();
        Coins(x.Id, 100000);
        var id = Give(x.Id, "Black Lotus");
        Set(x.Id, "Wear = 60");
        Store.Together(w => w.Execute("insert WorldScar (PlayerId, CopyId, Kind, At) values (@player, @id, 'bite', sysutcdatetime())", new { player = x.Id, id }));
        var mend = Things.Bench(x.Id).Mends.Single(m => m.Copy == id);
        var now = Things.MendIt(x.Id, id);
        var copy = Of(now, "Black Lotus").Copies.Single();
        Assert.Equal(("Moderately Played", 30, 100000 - mend.Coins), (copy.Grade, copy.Wear, now.Coins));
        Assert.True(copy.Worth - cards.Market.Worth("Black Lotus", 60, false) < mend.Coins);
        Assert.Empty(Part(now).Scars);
        Things.MendIt(x.Id, id);
        Things.MendIt(x.Id, id);
        Assert.Contains("need pressing", Assert.Throws<RefusedException>(() => Things.MendIt(x.Id, id)).Message);
    }

    [Fact]
    public void A_hand_gets_better_with_practice()
    {
        var x = Begin();
        Coins(x.Id, 100000);
        Assert.Contains("a real card", Assert.Throws<RefusedException>(() => Things.Forge(x.Id, "Black Lotus", new Fixed(0.5))).Message);
        var spoiled = Things.Forge(x.Id, "Giant Growth", new Fixed(0));
        Assert.Null(spoiled.Copy);
        var made = Things.Forge(x.Id, "Giant Growth", new Fixed(0.5));
        Assert.Equal((0, x.Cards.Single(c => c.Name == "Giant Growth").Count + 1), (made.Craft, Of(made.Player, "Giant Growth").Count));
        Assert.EndsWith(":0", Of(made.Player, "Giant Growth").Copies.Single(c => c.Id == made.Copy).Flaw);
        for (var i = 0; i < 10; i++)
            Things.Forge(x.Id, "Giant Growth", new Fixed(0));
        Assert.Equal((12, 2), (Things.Bench(x.Id).Made, Things.Bench(x.Id).Craft));
        Assert.EndsWith(":2", Of(Things.Forge(x.Id, "Giant Growth", new Fixed(0.5)).Player, "Giant Growth").Copies.MaxBy(c => c.Id).Flaw);
    }
}
