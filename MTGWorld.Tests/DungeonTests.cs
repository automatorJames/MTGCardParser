using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The dungeons as the server has them: who is at the end, what they guard, and the life that goes along from duel to duel.</summary>
[Collection(WithCards.Name)]
public sealed class DungeonTests : IDisposable
{
    static readonly DungeonDoor Crypt = new("dungeon/3", "crypt", 3, 0), Fort = new("castle/9/3", "foundry", 1, 3);
    readonly Cards _cards;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-dungeons", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    readonly MatchRegistry _matches;
    readonly Duels _duels;
    readonly DungeonModule _dungeons;

    public DungeonTests(Cards cards)
    {
        _cards = cards;
        _matches = new MatchRegistry(new(cards.Decks), new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 }, new NoHub(), new EngineInfo("test"), null);
        _duels = new Duels(cards.Game, cards.Store, _matches);
        _dungeons = cards.Services.GetRequiredService<DungeonModule>();
        _matches.Ended += x => _dungeons.Over(_matches, x);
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

    int Begin()
    {
        var x = _cards.Begin(4, 7).Id;
        _begun.Add(x);
        return x;
    }

    DungeonRunView Run(int player) => ((DungeonPart)_dungeons.View(player)).Run;
    DuelView Meet(int player, string post, string rival = "Juggernaut") => _duels.Begin(player, _cards.Store.Met(player, new Challenge(rival, rival, 2, 20, Place: $"dungeon/3/{post}")));

    static void Until(Func<bool> so, string what)
    {
        for (var i = 0; i < 3000 && !so(); i++)
            Thread.Sleep(10);
        Assert.True(so(), what);
    }

    /// <summary>The duel ends at once: it is settled for the player, or they give up.</summary>
    void End(int player, DuelView duel, bool won)
    {
        Until(() => _matches.Get(duel.Match).Snapshot(0).View is not null, "never dealt");
        if (won)
            _cards.Store.Settle(player, duel.Id, true);
        else
            _matches.Get(duel.Match).Concede(0);
        Assert.Equal(won, _duels.Leave(player, duel.Id).Won);
    }

    [Fact]
    public void Every_boss_has_forty_cards_that_are_out_by_then_and_that_the_game_can_play()
    {
        var calendar = _cards.Services.GetRequiredService<Calendar>();
        var wrong = from boss in Bosses.All
                    from deck in boss.Decks
                    let cards = boss.At(deck.From).Deck
                    from bad in cards.Where(c => !Starters.IsFree(c.Name) && (_cards.Pool.Card(c.Name) is null || !calendar.IsOut(c.Name, deck.From))).Select(c => $"{deck.DeckName}: {c.Name}")
                        .Concat(cards.Sum(c => c.Count) == 40 ? [] : [$"{deck.DeckName}: {cards.Sum(c => c.Count)} cards"])
                        .Concat(cards.Where(c => c.Count > 4 && !Starters.IsFree(c.Name)).Select(c => $"{deck.DeckName}: {c.Count} {c.Name}"))
                    select bad;
        Assert.Empty(wrong);
        Assert.All(Bosses.All, x => Assert.Equal(x.Kind == "hive" ? Bosses.Stronghold : 0, x.Decks[0].From));
        Assert.All(Dungeons.Kinds, x => Assert.NotNull(Bosses.Of(x, false, 0)));
        Assert.All(Enumerable.Range(0, 5), x => Assert.NotNull(Bosses.Of("crypt", true, x)));
        Assert.All(Bosses.All, x => Assert.Null(Rivals.Of(x.Name)));
    }

    [Fact]
    public void The_prize_told_at_the_door_is_out_and_stays_the_same()
    {
        var (market, calendar) = (_cards.Market, _cards.Services.GetRequiredService<Calendar>());
        var chance = new Random(5);
        for (var n = 0; n < 200; n++)
        {
            var released = n % 30;
            var prize = Dungeons.Prize(chance, Crypt with { Depth = 1 + n % 5 }, released, market, calendar);
            Assert.True(prize.Card is null || calendar.IsOut(prize.Card, released), prize.Card);
            Assert.True(prize.Pack is null || calendar.IndexOf(prize.Pack) <= released && prize.Packs is >= 1 and <= 3, prize.Pack);
            Assert.Equal(1, (prize.Card is null ? 0 : 1) + (prize.Pack is null ? 0 : 1) + (prize.Coins > 0 ? 1 : 0));
        }
        var x = Begin();
        var seen = _dungeons.Look(x, Crypt);
        Assert.Equal(("Big Agnes", 26, false), (seen.Boss, seen.Life, seen.Done));
        Assert.Equal(seen.Prize, _dungeons.Look(x, Crypt).Prize);
        Assert.Equal(("Captain Kaboom\u2019s Nephew", 24), (_dungeons.Look(x, Fort).Boss, _dungeons.Look(x, Fort).Life));
        Assert.Throws<RefusedException>(() => _dungeons.Look(x, Crypt with { Kind = "ballroom" }));
    }

    [Fact]
    public void The_hive_has_a_lid_on_until_its_queen_is_out_and_she_is_the_prize()
    {
        var x = Begin();
        var hive = new DungeonDoor(Dungeons.Hive, "hive", 4, 8);
        Assert.Throws<RefusedException>(() => _dungeons.Look(x, hive));
        Assert.Throws<RefusedException>(() => _dungeons.Enter(x, hive));
        // Nor is any other place the hive, or the hive any other.
        Assert.Throws<RefusedException>(() => Dungeons.Checked(hive with { Key = "dungeon/3" }));
        Assert.Throws<RefusedException>(() => Dungeons.Checked(hive with { Kind = "crypt" }));
        Assert.Equal("The Royal We", Dungeons.Boss(hive, Bosses.Stronghold).Own.DeckName);
        Assert.Equal("Our Whole Family", Dungeons.Boss(hive, 29).Own.DeckName);
        Assert.Equal(new DungeonPrize(Card: "Sliver Queen"), Dungeons.Prize(new Random(1), hive, Bosses.Stronghold, _cards.Market, _cards.Services.GetRequiredService<Calendar>()));
    }

    [Fact]
    public void Life_goes_along_from_duel_to_duel_and_the_fountain_gives_some_back_once()
    {
        var x = Begin();
        // On the road, and at any door, the life is that of the road.
        Assert.Equal(8, _duels.Begin(x, _cards.Store.Met(x, new Challenge("Juggernaut", null, 1, 20, Place: "dungeon/3"))) is var road ? road.You.Life : 0);
        End(x, road, true);
        _dungeons.Enter(x, Crypt);
        var first = Meet(x, "0");
        Assert.Equal((26, 9), (first.You.Life, first.Them.Life));
        End(x, first, true);
        Assert.Equal(26, Run(x).Life);
        // Nobody drinks it for nothing.
        Assert.Throws<RefusedException>(() => _dungeons.Drink(x));
        Assert.False(Run(x).Drunk);
        // Somebody hurts them.
        _cards.Store.Together(w => w.Execute("update WorldDungeonRun set Life = 7 where PlayerId = @x", new { x }));
        var second = Meet(x, "1");
        Assert.Equal(7, second.You.Life);
        End(x, second, true);
        Assert.Equal((7, false), (Run(x).Life, Run(x).Drunk));
        _dungeons.Drink(x);
        Assert.Equal((17, true), (Run(x).Life, Run(x).Drunk));
        Assert.Throws<RefusedException>(() => _dungeons.Drink(x));
        // To lose is to be out of it.
        End(x, Meet(x, "2"), false);
        Assert.Null(Run(x));
    }

    [Fact]
    public void Whoever_has_a_key_is_harder_and_their_chest_is_for_whoever_beats_them()
    {
        var x = Begin();
        _dungeons.Enter(x, Crypt);
        Assert.Contains("locked", Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("dungeon/3", 4))).Message);
        Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("dungeon/3", 7)));
        var duel = Meet(x, "turnkey0");
        // Six more than another there, and a card more.
        Assert.Equal((26, 15, 1), (duel.You.Life, duel.Them.Life, duel.Them.Cards));
        End(x, duel, true);
        Assert.NotNull(_dungeons.Open(x, new("dungeon/3", 4)).Card);
        Assert.Null(_dungeons.Open(x, new("dungeon/3", 4)).Card);
        Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("dungeon/3", 5)));
        // One that is no turnkey's name is nobody much.
        Assert.False(Dungeons.IsTurnkey("dungeon/3", "dungeon/3/turnkey3") || Dungeons.IsTurnkey("dungeon/3", "dungeon/4/turnkey0") || Dungeons.IsTurnkey("dungeon/3", "dungeon/3/w0"));
    }

    [Fact]
    public void Beating_a_turnkey_gives_back_some_life_and_never_more_than_one_came_with()
    {
        // Whoever plays here plays at random, and may well lose eight in a row. Each loss costs them a card, so that a deck that has lost a few hardly ever wins again: others take their place.
        for (var (n, x) = (0, 0); n < 40; n++)
        {
            if (n % 4 == 0)
                x = Begin();
            _dungeons.Enter(x, Crypt);
            _cards.Store.Together(w => w.Execute("update WorldDungeonRun set Life = @life where PlayerId = @x", new { x, life = n % 2 == 0 ? 12 : 26 }));
            var duel = _duels.Begin(x, _cards.Store.Met(x, new Challenge("Grizzly Bears", "Grizzly Bears", 1, 1, Place: "dungeon/3/turnkey0")));
            var match = _matches.Get(duel.Match);
            PlayOut(match);
            var left = match.Snapshot(0).View.Players.Single(p => p.Seat == 0).Life;
            if (_duels.Leave(x, duel.Id).Won != true)
                continue;
            Assert.Equal(Math.Min(26, left + Dungeons.Relief), Run(x).Life);
            return;
        }
        Assert.Fail("lost forty times");
    }

    static void PlayOut(Match match)
    {
        PromptView last = null;
        Until(() =>
        {
            var prompt = match.Snapshot(0).Prompt;
            if (prompt is not null && !ReferenceEquals(prompt, last))
                match.Human(0).Answer(DuelTests.Play(last = prompt));
            return match.Status().Phase is "over" or "error";
        }, "the duel was never over");
    }

    [Fact]
    public void What_is_left_after_a_duel_played_out_is_what_one_goes_on_with()
    {
        var x = Begin();
        for (var n = 0; n < 6; n++)
        {
            _dungeons.Enter(x, Crypt);
            var duel = _duels.Begin(x, _cards.Store.Met(x, new Challenge("Grizzly Bears", "Grizzly Bears", 1, 1, Place: "dungeon/3/0")));
            var match = _matches.Get(duel.Match);
            PromptView last = null;
            Until(() =>
            {
                var prompt = match.Snapshot(0).Prompt;
                if (prompt is not null && !ReferenceEquals(prompt, last))
                    match.Human(0).Answer(DuelTests.Play(last = prompt));
                return match.Status().Phase is "over" or "error";
            }, "the duel was never over");
            var left = match.Snapshot(0).View.Players.Single(p => p.Seat == 0).Life;
            if (_duels.Leave(x, duel.Id).Won != true)
            {
                Assert.Null(Run(x));
                continue;
            }
            Assert.Equal(left, Run(x).Life);
            Assert.Equal(left, Meet(x, "1").You.Life);
            return;
        }
        Assert.Fail("lost six times to someone with four life");
    }

    [Fact]
    public void The_great_chest_is_for_whoever_beats_the_boss_and_only_once()
    {
        var x = Begin();
        Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("dungeon/3", 0)));
        _dungeons.Enter(x, Crypt);
        var lesser = _dungeons.Open(x, new("dungeon/3", 0));
        Assert.NotNull(lesser.Card);
        Assert.Null(_dungeons.Open(x, new("dungeon/3", 0)).Card);
        Assert.Contains("Big Agnes", Assert.Throws<RefusedException>(() => _dungeons.Open(x, new("dungeon/3", 3))).Message);
        // Whatever the page says of them, they are who they are.
        var duel = Meet(x, "boss", "Grizzly Bears");
        Assert.Equal(("Big Agnes", "For Whom", 18, 1, 26), (duel.Foe, duel.DeckName, duel.Them.Life, duel.Them.Cards, duel.You.Life));
        Assert.Equal("For Whom", _duels.Current(x).DeckName);
        End(x, duel, true);
        Assert.True(_dungeons.Look(x, Crypt).Done);
        var told = _dungeons.Look(x, Crypt).Prize;
        var prize = _dungeons.Open(x, new("dungeon/3", 3));
        Assert.Equal(told, new DungeonPrize(prize.Card, prize.Pack, prize.Packs, prize.Coins));
        Assert.Equal((null, null, 0), (_dungeons.Open(x, new("dungeon/3", 3)) is var again ? again.Card : "", again.Pack, again.Coins));
        Assert.Equal(1, _cards.Ledger.Count(x, "dungeon"));
        _dungeons.Leave(x);
        Assert.Null(Run(x));
    }

    /// <summary>What a creature plays in there: still its own deck, of forty cards that are out and can be played, and better than outside, but with nothing in it that is beyond price.</summary>
    [Fact]
    public void Those_who_live_in_there_have_better_decks_than_outside()
    {
        var dwellers = new Dwellers(_cards.Pool, _cards.Services.GetRequiredService<CardCatalog>(), _cards.Decks, _cards.Market, _cards.Calendar);
        var ratings = new Ratings(_cards.Pool, _cards.Services.GetRequiredService<CardCatalog>(), _cards.Decks, _cards.Market);
        double Worth(Rival x) => x.Deck.Sum(c => c.Count * ratings.Of(c.Name).Score);
        var (wrong, same, all) = (new List<string>(), 0, 0);
        foreach (var released in new[] { 0, 3, 8, 14, 29 })
            foreach (var rival in Rivals.All.Where(x => _cards.Services.GetRequiredService<MTGWorld.Server.Printings>().SetOf(x.Name) is { } set && set.Index <= released))
            {
                var (was, now) = (Rivals.At(rival.Name, released), dwellers.At(Fort, rival.Name, released));
                var had = was.Deck.ToDictionary(x => x.Name, x => x.Count);
                // (Of what has no color there is little to choose from at first.)
                if (was.Deck.Any(c => !Starters.IsFree(c.Name) && _cards.Pool.Card(c.Name).Colors.Count > 0))
                {
                    all++;
                    if (Worth(now) < Worth(was) + 5)
                        same++;
                }
                if (now.Name != rival.Name || now.DeckName != was.DeckName || now.Deck.Sum(x => x.Count) != was.Deck.Sum(x => x.Count) || now.Deck.Where(x => rival.IsOwn(x.Name)).Sum(x => x.Count) < was.Deck.Where(x => rival.IsOwn(x.Name)).Sum(x => x.Count))
                    wrong.Add($"{rival.Name} at {released} isn't itself any more");
                if (Balance.Burns(now.Deck) > Math.Max(Balance.MostQuickBurn, Balance.Burns(was.Deck)))
                    wrong.Add($"{rival.Name} at {released} burns too much");
                wrong.AddRange(now.Deck.Where(x => x.Count > 4 && !Starters.IsFree(x.Name) && x.Count > had.GetValueOrDefault(x.Name) || !had.ContainsKey(x.Name) && (_cards.Decks.Definition(x.Name) is null || !_cards.Calendar.IsOut(x.Name, released) || _cards.Market.Of(x.Name).Price >= Market.Precious))
                    .Select(x => $"{rival.Name} at {released} has {x.Count} {x.Name}"));
            }
        Assert.Empty(wrong);
        // A few are as good as they can be already.
        Assert.InRange(same, 0, all / 10);
        Assert.Equal(dwellers.At(Fort, "Craw Wurm", 0).Deck, dwellers.At("Craw Wurm", 0, Dwellers.Swaps(Fort)).Deck);
        Assert.Equal(Rivals.At("Craw Wurm", 0).Deck, dwellers.At("Craw Wurm", 0, 0).Deck);
    }
}
