using System.Collections.Concurrent;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>A module like any other, but for the tests: it says what it was told of, and has a table that is dropped at the end of the run.</summary>
public sealed class Probe(WorldStore store, WorldGame game, Ledger ledger, Duels duels) : IWorldModule
{
    public static readonly string Table = $"WorldProbe{Environment.ProcessId}";
    public readonly ConcurrentQueue<Deed> Told = [];
    /// <summary>Something that gets in the way of the next deed's own work, once.</summary>
    public Action<Work, Deed> Trouble;
    public string Key => "probe";
    public string Tables => $"if object_id('{Table}') is null create table {Table} (PlayerId int not null constraint PK_{Table} primary key references WorldPlayer on delete cascade, Times int not null)";
    public void Map(RouteGroupBuilder world) => world.MapGet("/probe", () => (game, ledger, duels) is (not null, not null, not null));

    public void Poke(int player) => store.Together(w =>
    {
        if (w.Execute($"update {Table} set Times += 1 where PlayerId = @player", new { player }) == 0)
            w.Execute($"insert {Table} (PlayerId, Times) values (@player, 1)", new { player });
    });

    public object View(int player) => store.Together(w => w.Scalar<int?>($"select Times from {Table} where PlayerId = @player", new { player })) is { } times ? new { times } : null;

    public void With(Work w, Deed deed) => Interlocked.Exchange(ref Trouble, null)?.Invoke(w, deed);

    public void On(Deed deed)
    {
        Told.Enqueue(deed);
        if (deed.Subject == "trouble")
            throw new InvalidOperationException("No matter.");
    }
}

[Collection(WithCards.Name)]
public sealed class ModuleTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    Probe Probe => cards.Services.GetRequiredService<Probe>();

    PlayerView Begin(int color = 4)
    {
        var x = cards.Game.Begin(color, 7);
        _begun.Add(x.Id);
        return x;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    [Fact]
    public void A_module_is_found_has_its_table_and_its_part_of_the_view()
    {
        var x = Begin();
        Assert.False(x.Parts.ContainsKey("probe"));
        Probe.Poke(x.Id);
        Probe.Poke(x.Id);
        var part = JsonSerializer.SerializeToElement(cards.Game.Open(x.Id), WorldStore.Json).GetProperty("parts").GetProperty("probe");
        Assert.Equal(2, part.GetProperty("times").GetInt32());
        // What belonged to a game goes with it, whichever module it was.
        cards.Store.End(x.Id);
        _begun.Remove(x.Id);
        using var db = cards.Store.Open();
        Assert.Equal(0, db.ExecuteScalar<int>($"select count(*) from {Probe.Table} where PlayerId = {x.Id}"));
    }

    [Fact]
    public void The_table_of_a_run_that_was_killed_is_swept_up_and_no_other()
    {
        // No program has such a number: they are multiples of four.
        const string Left = "WorldProbe2147483645", Full = "WorldProbe2147483643";
        using var db = cards.Store.Open();
        bool Is(string table) => db.ExecuteScalar<int?>($"select object_id('{table}')") is not null;
        try
        {
            db.Execute($"create table {Left} (N int); create table {Full} (N int); insert {Full} values (1)");
            cards.SweepUp();
            Assert.Equal((false, true, true), (Is(Left), Is(Full), Is(Probe.Table)));
        }
        finally
        {
            db.Execute($"drop table if exists {Left}; drop table if exists {Full}");
        }
    }

    [Fact]
    public void A_module_hears_of_what_was_done_and_not_of_what_was_undone()
    {
        var x = Begin();
        Assert.Throws<InvalidOperationException>(() => cards.Store.Together(w =>
        {
            w.Deed(x.Id, "jump", "undone");
            throw new InvalidOperationException();
        }));
        cards.Ledger.Add(x.Id, "jump", "trouble");
        cards.Ledger.Add(x.Id, "jump", "ditch", 2, new { deep = 3 });
        Assert.Equal([("trouble", 1, 0), ("ditch", 2, 3)], Probe.Told.Where(d => d.Player == x.Id && d.Kind == "jump").Select(d => (d.Subject, d.Count, d.Get<int>("deep"))));
        Assert.Equal(37, Probe.Told.Count(d => d.Player == x.Id && d.Kind == "card"));
    }

    [Fact]
    public void The_ledger_counts_what_was_done()
    {
        var x = Begin();
        cards.Ledger.Add(x.Id, "jump", "ditch", 2);
        cards.Ledger.Add(x.Id, "jump", "ditch", 3, new { deep = 3 });
        cards.Ledger.Add(x.Id, "jump", "fence");
        Assert.Equal((6, 5, 0), (cards.Ledger.Count(x.Id, "jump"), cards.Ledger.Count(x.Id, "jump", "ditch"), cards.Ledger.Count(x.Id, "jump", "wall")));
        Assert.Equal((2, "ditch"), (cards.Ledger.First(x.Id, "jump").Count, cards.Ledger.First(x.Id, "jump").Subject));
        Assert.Null(cards.Ledger.First(x.Id, "jump", "wall"));
        Assert.Equal(["fence", "ditch"], cards.Ledger.Latest(x.Id, "jump", 2).Select(d => d.Subject));
        Assert.Equal((2, 5), cards.Ledger.Tallies(x.Id, "jump").Where(t => t.Subject == "ditch").Select(t => (t.Times, t.Count)).Single());
        // Each card a game begins with is a deed too.
        Assert.Equal(37, cards.Ledger.Count(x.Id, "card"));
    }

    [Fact]
    public void Duels_are_in_the_ledger_and_say_how_one_has_fared()
    {
        var x = Begin();
        int Stake() => cards.Store.Stake(x.Id, "Juggernaut", "Craw Wurm", "Juggernaut", "none", new Staked([], null, 5, "Woods", "the Juggernaut", 3, "a hill"));
        cards.Store.Settle(x.Id, Stake(), true, 9);
        cards.Store.Settle(x.Id, Stake(), false, 12);
        cards.Store.Settle(x.Id, Stake(), true, 7);
        var drawn = Stake();
        cards.Store.Draw(x.Id, drawn, 30);
        cards.Store.Draw(x.Id, drawn, 30);
        Assert.Equal(("Juggernaut", 4, 2, 1), cards.Ledger.Duels(x.Id).Select(f => (f.Creature, f.Met, f.Won, f.Lost)).Single());
        var first = cards.Ledger.First(x.Id, "duel", "Juggernaut");
        Assert.Equal((true, 9, 3, "Woods", "a hill", "Juggernaut"), (first.Get<bool>("won"), first.Get<int>("turns"), first.Get<int>("strength"), first.Get<string>("deckName"), first.Get<string>("place"), first.Get<string>("card")));
        Assert.Null(cards.Ledger.Latest(x.Id, "duel", 1)[0].Get<bool?>("won"));
    }

    static JsonElement Json(object x) => JsonSerializer.SerializeToElement(x);

    [Fact]
    public void What_the_client_keeps_is_there_when_the_game_is_opened_again()
    {
        var x = Begin();
        cards.Store.Keep(x.Id, "place", Json(new { x = 3.5, y = 7 }));
        cards.Store.Keep(x.Id, "place", Json(new { x = 4.5, y = 7 }));
        cards.Store.Keep(x.Id, "beaten-guards", Json(new[] { 1, 2 }));
        var state = cards.Game.Open(x.Id).State;
        Assert.Equal(["beaten-guards", "place", "released"], state.Keys.Order());
        Assert.Equal(4.5, state["place"].GetProperty("x").GetDouble());
        Assert.Equal("[1,2]", cards.Store.State(x.Id, "beaten-guards"));
        Assert.Null(cards.Store.State(x.Id, "nothing"));
        foreach (var key in new[] { "Place", "", "a b", "released", new string('a', 33), null })
            Assert.Throws<RefusedException>(() => cards.Store.Keep(x.Id, key, Json(1)));
        Assert.Throws<RefusedException>(() => cards.Store.Keep(x.Id, "place", Json(new string('a', WorldStore.Largest))));
        Assert.Throws<RefusedException>(() => cards.Store.Keep(int.MaxValue, "place", Json(1)));
    }
}
