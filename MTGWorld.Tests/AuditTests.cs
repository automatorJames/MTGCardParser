using Dapper;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>What goes wrong now and then, a database that is away, work done over again, two requests at once, costs nobody a card, a coin or a duel, and no server its life.</summary>
[Collection(WithCards.Name)]
public sealed class AuditTests : IDisposable
{
    readonly Cards _cards;
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-audit", Guid.NewGuid().ToString("N"));
    readonly List<int> _begun = [];
    MatchRegistry _matches;
    Duels _duels;
    DraftModule _module;
    Drafts Hall => _module.Drafts;
    Probe Probe => _cards.Services.GetRequiredService<Probe>();
    WorldStore Store => _cards.Store;

    public AuditTests(Cards cards)
    {
        _cards = cards;
        Start();
    }

    /// <summary>A server started, or started again on the same folder.</summary>
    void Start()
    {
        _module?.Dispose();
        var settings = new DuelSettings { MatchesFolder = Path.Combine(_folder, "matches"), LogsFolder = Path.Combine(_folder, "games"), BotActionDelayMs = 0 };
        _matches = new MatchRegistry(new(_cards.Decks), settings, new NoHub(), new EngineInfo("test"), null);
        _module = new DraftModule(Store, _cards.Services.GetRequiredService<Calendar>(), _cards.Market, _cards.Pool, _cards.Services.GetRequiredService<CardCatalog>(), _cards.Decks, _matches);
        _duels = new Duels(_cards.Game, Store, _matches);
        _duels.Restore();
    }

    public void Dispose()
    {
        Probe.Trouble = null;
        _module.Dispose();
        foreach (var match in _matches.All.ToList())
            _matches.Discard(match.Id);
        foreach (var id in _begun)
            Store.End(id);
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
        }
    }

    int Begin(int coins = 0)
    {
        var x = _cards.Game.Begin(4, 7).Id;
        _begun.Add(x);
        if (coins > 0)
            Store.Grant(x, coins);
        return x;
    }

    static void Until(Func<bool> so, string what)
    {
        for (var i = 0; i < 3000; i++)
        {
            if (so())
                return;
            Thread.Sleep(20);
        }
        Assert.Fail(what);
    }

    Match Asked(string id)
    {
        Until(() => _matches.Get(id).Snapshot(0).Prompt is not null, "nothing was asked");
        return _matches.Get(id);
    }

    /// <summary>The same duels, with the database away.</summary>
    Duels Cut() => new(_cards.Game, new WorldStore("Server=localhost;Database=NoSuchWorld;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=2", Store.Printings, _cards.Services.GetRequiredService<Modules>()), _matches);

    [Fact]
    public void Tidying_up_and_stopping_while_the_database_is_away_loses_no_duel_and_doesnt_end_the_server()
    {
        var x = Begin();
        var duel = _duels.Begin(x, new Challenge("Juggernaut", null, 1, 20));
        Asked(duel.Match);
        Assert.Null(Record.Exception(() => Cut().Tidy(DateTime.UtcNow.AddHours(1))));
        Assert.Equal(duel.Id, _duels.Current(x).Id);
        Asked(duel.Match);
        Assert.Null(Record.Exception(() => Cut().Stop()));
        Start();
        Assert.Equal(duel.Id, _duels.Current(x).Id);
        Asked(duel.Match);
    }

    [Fact]
    public void A_duel_that_couldnt_be_settled_as_it_ended_is_settled_before_the_table_is_cleared()
    {
        var x = Begin();
        var duel = _duels.Begin(x, new Challenge("Juggernaut", null, 1, 20));
        var match = Asked(duel.Match);
        Probe.Trouble = (_, _) => throw new InvalidOperationException("The database is away.");
        match.Concede(0);
        Until(() => match.Status().Phase == "over" && Probe.Trouble is null, "it was never over");
        Thread.Sleep(200);
        Assert.Null(Store.Ante(x, duel.Id).Won);
        _duels.Tidy(DateTime.UtcNow.AddHours(1));
        Assert.Null(_duels.Current(x));
        Assert.Equal(false, Store.Ante(x, duel.Id).Won);
    }

    [Fact]
    public void A_guardian_beaten_brings_everything_or_is_beaten_over_again()
    {
        var x = Begin();
        var guardian = Guardians.All[0].Key;
        var duel = _cards.Services.GetRequiredService<GuardianModule>().Begin(x, guardian, "keep/3");
        void Away(Work w, Deed deed)
        {
            if (deed.Kind == "guardian")
                throw new InvalidOperationException("The database is away.");
            Probe.Trouble = Away;
        }
        Probe.Trouble = Away;
        var coins = _cards.Game.Open(x).Coins;
        // The match's thread and the page ask for the same.
        Record.Exception(() => Store.Settle(x, duel.Id, true));
        Probe.Trouble = null;
        Store.Settle(x, duel.Id, true);
        var part = (GuardiansPart)_cards.Services.GetRequiredService<GuardianModule>().View(x);
        Assert.Equal((guardian, 3), (Assert.Single(part.Beaten).Key, part.Beaten[0].Offer.Count));
        Assert.True(_cards.Game.Open(x).Coins >= coins + GuardianModule.Coins(0));
    }

    [Fact]
    public void Someone_met_while_another_duel_is_on_is_told_apart_from_whom_that_is_with()
    {
        var x = Begin();
        var guard = new Challenge("Juggernaut", "Gatekeeper", 4, 34, Place: "keep/3");
        var duel = _duels.Begin(x, guard);
        Assert.False(duel.Older);
        // Asked for twice it is the same duel; another guard, or somebody on the road, isn't beaten by it.
        var again = _duels.Begin(x, guard);
        Assert.Equal((duel.Id, false), (again.Id, again.Older));
        foreach (var other in new[] { guard with { Place = "keep/4" }, guard with { Place = null }, new Challenge("Serra Angel", "Serra Angel", 5, 20) })
            Assert.Equal((duel.Id, true), (_duels.Begin(x, other).Id, _duels.Begin(x, other).Older));
    }

    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Delete)]
    public void A_duel_whose_file_something_else_has_open_for_a_moment_is_still_there(FileShare share)
    {
        var x = Begin();
        var duel = _duels.Begin(x, new Challenge("Juggernaut", null, 1, 20));
        Asked(duel.Match);
        _duels.Tidy(DateTime.UtcNow.AddHours(1));
        var held = new FileStream(Path.Combine(_folder, "matches", $"{duel.Match}.json"), FileMode.Open, FileAccess.Read, share);
        using var free = new Timer(_ => held.Dispose(), null, 120, Timeout.Infinite);
        Assert.Equal(duel.Id, _duels.Current(x)?.Id);
        Asked(duel.Match);
    }

    [Fact]
    public void A_duel_put_by_and_asked_for_twice_at_once_is_one_duel()
    {
        var x = Begin();
        var duel = _duels.Begin(x, new Challenge("Juggernaut", null, 1, 20));
        Asked(duel.Match);
        for (var n = 0; n < 5; n++)
        {
            _duels.Tidy(DateTime.UtcNow.AddHours(1));
            Assert.Empty(_matches.All);
            var got = Enumerable.Range(0, 6).AsParallel().WithDegreeOfParallelism(6).Select(_ => _duels.Current(x) is null ? null : _matches.Get(duel.Match)).ToList();
            Assert.Single(got.Distinct());
            Assert.NotNull(got[0]);
            Asked(duel.Match);
        }
    }

    DraftView Drafted(int x, bool lent = false)
    {
        var view = Hall.Begin(x, new SignUp("Nether Wallop", "lea", 1, lent));
        while (view.Phase == "picking")
            view = Hall.Take(x, new PickBody(view.Round, view.Pick, view.Pack[0].Name));
        return Hall.Submit(x, Hall.Suggest(x));
    }

    [Fact]
    public void What_is_done_after_the_database_undid_the_work_isnt_done_twice()
    {
        var x = Begin();
        var (coins, tries) = (_cards.Game.Open(x).Coins, 0);
        Store.Together(w =>
        {
            if (tries++ == 0)
                w.Execute("rollback transaction");
            w.Coins(x, 100);
        });
        Assert.Equal((2, coins + 100), (tries, _cards.Game.Open(x).Coins));
    }

    [Fact]
    public void A_prize_is_paid_though_the_database_had_the_work_done_over()
    {
        var x = Begin(5000);
        Drafted(x);
        Hall.Play(x);
        var coins = Hall.GetUp(x).Coins;
        var tries = 0;
        Probe.Trouble = (w, _) => { tries++; w.Execute("rollback transaction"); };
        Hall.Leave(x);
        Assert.Equal(1, tries);
        Assert.Equal((1, coins + Prize.For(8, Hall.Offers(x)[0].Fee).Coins), (_cards.Ledger.Count(x, "draft"), _cards.Game.Open(x).Coins));
    }

    [Fact]
    public void A_match_of_a_draft_that_is_gone_isnt_lost_by_getting_up_from_it()
    {
        var x = Begin(5000);
        Drafted(x);
        var view = Hall.Play(x);
        Asked(view.Match);
        _matches.Discard(view.Match);
        view = Hall.GetUp(x);
        Assert.True(view is { CanPlay: true, Match: null });
        // Begun again, it is lost like any other.
        view = Hall.Play(x);
        Asked(view.Match);
        Assert.False(Hall.GetUp(x).CanPlay);
    }

    [Fact]
    public void Going_home_twice_from_a_draft_with_lent_cards_doesnt_lose_the_choice_of_them()
    {
        var x = Begin(5000);
        Drafted(x, lent: true);
        Hall.Play(x);
        Hall.GetUp(x);
        Hall.Leave(x);
        Assert.NotNull(Hall.Current(x).Keep);
        Record.Exception(() => Hall.Leave(x));
        Assert.NotNull(Hall.Current(x)?.Keep);
        Hall.Keep(x, new KeepBody([0]));
        Hall.Leave(x);
        Assert.Null(Hall.Current(x));
        Assert.Single(Store.Copies(x), c => c.How == "kept");
    }

    [Fact]
    public void The_fence_doesnt_take_a_card_that_the_deck_needs()
    {
        var x = Begin();
        var market = _cards.Services.GetRequiredService<MarketModule>();
        var needed = _cards.Game.Open(x).Decks[0].Main.First(c => !Starters.IsFree(c.Name));
        Store.Together(w => w.Execute("update WorldCopy set Wear = 90 where PlayerId = @x and Name = @Name", new { x, needed.Name }));
        // One more than the deck needs may go, and then no other.
        Store.Together(w => w.Gain(x, new NewCopy(needed.Name, "found", null, "lea", Wear: 90)));
        for (var spare = Store.Copies(x).Count(c => c.Name == needed.Name) - needed.Count; spare > 0; spare--)
            market.Sell(x, 1, Store.Copies(x).First(c => c.Name == needed.Name).Id);
        Assert.Contains("deck needs", Assert.Throws<RefusedException>(() => market.Sell(x, 1, Store.Copies(x).First(c => c.Name == needed.Name).Id)).Message);
        Assert.Equal(needed.Count, Store.Copies(x).Count(c => c.Name == needed.Name));
    }

    [Fact]
    public void What_a_page_saved_earlier_never_takes_the_place_of_what_it_saved_later()
    {
        var x = Begin();
        static System.Text.Json.JsonElement Of(int n) => System.Text.Json.JsonSerializer.SerializeToElement(n);
        Store.Keep(x, "world", Of(2), "a", 2);
        Store.Keep(x, "world", Of(1), "a", 1);
        Assert.Equal("2", Store.State(x, "world"));
        // Another key, another page and one that doesn't count are none of its business.
        Store.Keep(x, "dueled", Of(1), "a", 1);
        Store.Keep(x, "world", Of(3), "b", 1);
        Assert.Equal(("1", "3"), (Store.State(x, "dueled"), Store.State(x, "world")));
        Store.Keep(x, "world", Of(4));
        Store.Keep(x, "world", Of(5), "b", 2);
        Assert.Equal("5", Store.State(x, "world"));
        // Whatever order they come in when they come at once.
        Enumerable.Range(3, 40).AsParallel().WithDegreeOfParallelism(8).ForAll(n => Store.Keep(x, "world", Of(n), "b", n));
        Assert.Equal("42", Store.State(x, "world"));
    }

    [Fact]
    public void Duels_that_were_played_leave_nothing_behind_in_the_server()
    {
        var x = Begin();
        var many = int.TryParse(Environment.GetEnvironmentVariable("AUDIT_DUELS"), out var asked) ? asked : 6;
        var played = new List<WeakReference>();
        var log = new List<string>();
        for (var n = 0; n < many; n++)
        {
            played.Add(Played(x, n % 5 == 4));
            if (n % 20 == 19 || n == many - 1)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                using var me = System.Diagnostics.Process.GetCurrentProcess();
                log.Add($"{n + 1}: {GC.GetTotalMemory(true) >> 20} MB kept, {me.PrivateMemorySize64 >> 20} MB private, {me.Threads.Count} threads, {me.HandleCount} handles, {played.Count(p => p.IsAlive)} matches alive, {_matches.All.Count()} there, {Files("matches")} saved, {Files("games")} logs of {Size("games") >> 10} kB");
            }
        }
        if (many > 6)
            File.WriteAllLines("C:/tmp/ow/audit/duels.log", log);
        Assert.Empty(_matches.All);
        Assert.Equal(0, Files("matches"));
        Until(() => { GC.Collect(); GC.WaitForPendingFinalizers(); return played.Count(p => p.IsAlive) <= 1; }, "matches that are over are still held: " + string.Join("\n", log));

        int Files(string of) => Directory.Exists(Path.Combine(_folder, of)) ? Directory.GetFiles(Path.Combine(_folder, of), "*", SearchOption.AllDirectories).Length : 0;
        long Size(string of) => new DirectoryInfo(Path.Combine(_folder, of)).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
    }

    /// <summary>One duel, played to its end or left in the middle of it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    WeakReference Played(int player, bool left)
    {
        var duel = _duels.Begin(player, new Challenge("Juggernaut", null, 1, 20));
        var match = Asked(duel.Match);
        object last = null;
        var answers = 0;
        Until(() =>
        {
            var prompt = match.Snapshot(0).Prompt;
            if (prompt is not null && !ReferenceEquals(prompt, last))
            {
                last = prompt;
                match.Human(0).Answer(DuelTests.Play(prompt));
                answers++;
            }
            return left && answers > 10 || match.Status().Phase is "over" or "error";
        }, "the duel was never over");
        Assert.Null(match.Status().Error);
        _duels.Leave(player, duel.Id);
        return new WeakReference(match);
    }

    [Fact]
    public void The_smith_is_paid_once_for_one_mending_asked_for_twice()
    {
        var x = Begin(100_000);
        var things = _cards.Services.GetRequiredService<Things>();
        for (var n = 0; n < 8; n++)
        {
            var id = Store.Together(w => w.Gain(x, new NewCopy("Black Lotus", "found", null, "lea", Wear: 30)));
            var (coins, cost) = (_cards.Game.Open(x).Coins, things.Bench(x).Mends.Single(m => m.Copy == id));
            Enumerable.Range(0, 2).AsParallel().WithDegreeOfParallelism(2).ForAll(_ =>
            {
                try
                {
                    things.MendIt(x, id);
                }
                catch (RefusedException)
                {
                }
            });
            var spent = Store.Together(w => w.Query<string>("select Detail from WorldDeed where PlayerId = @x and Kind = 'mended' and json_value(Detail, '$.copy') = @id", new { x, id = id.ToString() }))
                .Sum(d => System.Text.Json.JsonDocument.Parse(d).RootElement.GetProperty("coins").GetInt32());
            Assert.Equal(coins - spent, _cards.Game.Open(x).Coins);
            // Each mending that was paid for made the card a grade better.
            var mended = Store.Together(w => w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @x and Kind = 'mended' and json_value(Detail, '$.copy') = @id", new { x, id = id.ToString() }));
            var grades = Condition.Grades.Select(g => g.From).ToList();
            Assert.Equal(mended, grades.IndexOf(30) - grades.IndexOf(Store.Copies(x).Single(c => c.Id == id).Wear));
        }
    }
}
