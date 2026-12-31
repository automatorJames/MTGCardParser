using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The keeps as dungeons: one life for everybody in there, their lord at the end of it, and who lodges there, with what they have put by.</summary>
[Collection(WithCards.Name)]
public sealed class KeepTests : IDisposable
{
    static readonly DungeonDoor Bones = new("hold/2", "bones", 3, 2);
    readonly Cards _cards;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-keeps", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    readonly MatchRegistry _matches;
    readonly Duels _duels;
    readonly DungeonModule _dungeons;
    readonly GuardianModule _guardians;

    public KeepTests(Cards cards)
    {
        _cards = cards;
        _matches = new MatchRegistry(new(cards.Decks), new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 }, new NoHub(), new EngineInfo("test"), null);
        _duels = new Duels(cards.Game, cards.Store, _matches);
        _dungeons = cards.Services.GetRequiredService<DungeonModule>();
        _guardians = ActivatorUtilities.CreateInstance<GuardianModule>(cards.Services, _duels);
        _matches.Ended += x => _dungeons.Over(_matches, x);
    }

    public void Dispose()
    {
        foreach (var match in _matches.All.ToList())
            _matches.Discard(match.Id);
        foreach (var id in _begun)
            _cards.Store.End(id);
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    int Begin()
    {
        var x = _cards.Begin(4, 7).Id;
        _begun.Add(x);
        return x;
    }

    DungeonPart Part(int player) => (DungeonPart)_dungeons.View(player);
    int Hurt(int player, int life) => _cards.Store.Together(w => w.Execute("update WorldDungeonRun set Life = @life where PlayerId = @player", new { player, life }));

    void End(int player, DuelView duel, bool won)
    {
        for (var i = 0; i < 3000 && _matches.Get(duel.Match).Snapshot(0).View is null; i++)
            Thread.Sleep(10);
        if (won)
            _cards.Store.Settle(player, duel.Id, true);
        else
            _matches.Get(duel.Match).Concede(0);
        Assert.Equal(won, _duels.Leave(player, duel.Id).Won);
    }

    [Fact]
    public void Each_keep_has_a_lord_and_somebody_who_lodges_there_and_nothing_else_is_one()
    {
        Assert.Equal(6, Keeps.All.Count);
        foreach (var x in Keeps.All)
        {
            Assert.Contains(Guardians.Of(x.Lord), Guardians.All);
            Assert.Contains(Guardians.Of(x.Lodger), Guardians.Lodgers);
            Assert.Equal(new DungeonDoor(x.Key, x.Kind, 4, x.Land), Dungeons.Checked(new(x.Key, x.Kind, 4, x.Land)));
            Assert.Throws<RefusedException>(() => Dungeons.Checked(new(x.Key, "crypt", 4, x.Land)));
        }
        Assert.Throws<RefusedException>(() => Dungeons.Checked(new("hold/5", "bones", 4, 5)));
        Assert.Throws<RefusedException>(() => Dungeons.Checked(new("dungeon/3", "bones", 4, 2)));
    }

    [Fact]
    public void One_life_has_to_do_for_all_of_it_the_lord_too()
    {
        var x = Begin();
        var door = _dungeons.Look(x, Bones);
        Assert.Equal(("King Ossric the Hale", Dungeons.KeepLife, 3, false), (door.Boss, door.Life, door.Prize.Packs, door.Done));
        Assert.True(_cards.Market.Of(door.Prize.Card).Rarity >= 1);
        // Out of a keep a guardian is met as anyone is at a table.
        Assert.Equal(20, _guardians.Meet(x, "ossric").You.Life);
        _dungeons.Enter(x, Bones);
        var first = _duels.Begin(x, _cards.Store.Met(x, new Challenge("Juggernaut", "Juggernaut", 2, 20, Place: "hold/2/0")));
        Assert.Equal(Dungeons.KeepLife, first.You.Life);
        End(x, first, true);
        var key = _duels.Begin(x, _cards.Store.Met(x, new Challenge("Juggernaut", "Juggernaut", 2, 20, Place: "hold/2/turnkey1")));
        Assert.Equal(1, key.Them.Cards);
        Assert.Null(key.PayOff);
        End(x, key, true);
        Assert.NotNull(_dungeons.Open(x, new("hold/2", 5)).Card);
        Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("hold/2", 4)));
        Assert.NotNull(_dungeons.Open(x, new("hold/2", 11)).Card);
        Hurt(x, 5);
        _dungeons.Drink(x);
        Assert.Equal(5 + Dungeons.KeepDraught, Part(x).Run.Life);
        Assert.Equal(17, _guardians.Meet(x, "ossric").You.Life);
        // Another guardian has nothing to do with it.
        Assert.Equal(20, _guardians.Meet(x, "simmer").You.Life);
        var lord = _guardians.Begin(x, "ossric", null);
        Assert.Equal(17, lord.You.Life);
        Assert.True(Part(x).Run.Dueling);
        End(x, lord, false);
        Assert.Null(Part(x).Run);
        // All or nothing, but for what was in a chest.
        _dungeons.Enter(x, Bones);
        Assert.Equal((Dungeons.KeepLife, false), (Part(x).Run.Life, Part(x).Run.Drunk));
        Assert.Null(_dungeons.Open(x, new("hold/2", 5)).Card);
    }

    [Fact]
    public void The_great_chest_is_for_whoever_beats_the_lord_and_they_are_a_guardian_like_before()
    {
        var x = Begin();
        _dungeons.Enter(x, Bones);
        Assert.Contains("Ossric", Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("hold/2", 3))).Message);
        End(x, _guardians.Begin(x, "ossric", null), true);
        Assert.Single(((GuardiansPart)_guardians.View(x)).Beaten);
        var told = _dungeons.Look(x, Bones);
        Assert.True(told.Done);
        var prize = _dungeons.Open(x, new("hold/2", 3));
        Assert.Equal(told.Prize, new DungeonPrize(prize.Card, prize.Pack, prize.Packs, prize.Coins));
        Assert.Null(_dungeons.Open(x, new("hold/2", 3)).Card);
        Assert.Equal((1, 0), (_cards.Ledger.Count(x, "hold"), _cards.Ledger.Count(x, "dungeon")));
        Assert.Throws<RefusedException>(() => _guardians.Begin(x, "ossric", null));
    }

    [Fact]
    public void A_lord_who_was_beaten_before_there_was_more_than_a_hall_is_beaten()
    {
        var x = Begin();
        _cards.Store.Together(w => { w.Deed(x, "duel", "guardian/ossric", 1, new { won = true, turns = 9, strength = 5, foe = "King Ossric", kind = Balance.Guardian }); return true; });
        Assert.True(_dungeons.Look(x, Bones).Done);
        _dungeons.Enter(x, Bones);
        Assert.NotNull(_dungeons.Open(x, new("hold/2", 3)).Card);
    }

    [Fact]
    public void The_lodger_is_beaten_once_brings_no_set_nearer_and_leaves_a_trove()
    {
        var x = Begin();
        _dungeons.Enter(x, Bones);
        foreach (var box in new[] { 7, 8, 9 })
            Assert.Contains("Doctor Lint", Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("hold/2", box))).Message);
        // To lose to them is to be put out, as anywhere in there.
        End(x, _guardians.Begin(x, "lint", null), false);
        Assert.Null(Part(x).Run);
        _dungeons.Enter(x, Bones);
        var duel = _guardians.Begin(x, "lint", null);
        Assert.Equal((Dungeons.KeepLife, "Doctor Lint"), (duel.You.Life, duel.Foe));
        Assert.Contains("Underworld Dreams", duel.Them.InPlay);
        End(x, duel, true);
        Assert.NotNull(Part(x).Run);
        Assert.Equal(["lint"], Part(x).Lodgers);
        Assert.Equal((0, 0), (_cards.Store.Released(x), ((GuardiansPart)_guardians.View(x)).Beaten.Count));
        Assert.True(_guardians.Meet(x, "lint").Beaten);
        Assert.Throws<RefusedException>(() => _guardians.Begin(x, "lint", null));
        // They stay beaten and their trove stays open however the run ends.
        _dungeons.Leave(x);
        Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("hold/2", 7)));
        _dungeons.Enter(x, Bones);
        var dear = _dungeons.Open(x, new("hold/2", 7));
        Assert.True(_cards.Market.Of(dear.Card).Price >= Market.Precious, $"{dear.Card}: {_cards.Market.Of(dear.Card).Price}");
        var shine = _dungeons.Open(x, new("hold/2", 8));
        Assert.Single(shine.More);
        var good = _cards.Store.Together(w => w.Copies(x)).Where(c => c.Wear == 0 && c.Foil == Condition.Foils && (c.Name == shine.Card || c.Name == shine.More[0])).ToList();
        Assert.True(good.Count >= 2);
        var velvet = _dungeons.Open(x, new("hold/2", 9));
        Assert.Equal((3, 400), (velvet.Packs, velvet.Coins));
        foreach (var box in new[] { 7, 8, 9 })
            Assert.Equal((null, null, 0), (_dungeons.Open(x, new("hold/2", box)) is var again ? again.Card : "", again.Pack, again.Coins));
        Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("hold/2", 16)));
    }

    [Fact]
    public void What_is_in_a_trove_is_out_and_worth_having_at_any_time()
    {
        var calendar = _cards.Services.GetRequiredService<Calendar>();
        foreach (var keep in Keeps.All)
            for (var released = 0; released < calendar.Sets.Count; released += 4)
                foreach (var box in new[] { 7, 8, 9 })
                {
                    var (cards, pack, packs, coins) = Dungeons.Trove(new Random(released * 7 + keep.Land), box, keep, released, _cards.Market, _cards.Pool, calendar);
                    Assert.All(cards, c => Assert.True(calendar.IsOut(c.Card, released) && _cards.Market.Of(c.Card).Price > 0, c.Card));
                    Assert.Equal(cards.Count, cards.Select(c => c.Card).Distinct().Count());
                    Assert.True(cards.Count > 0 || (pack is not null && packs > 0 && coins > 0));
                }
    }
}
