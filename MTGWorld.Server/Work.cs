using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;

namespace MTGWorld.Server;

/// <summary>
/// One copy of a card. Wear goes from 0, mint, to 100, ruined (<see cref="Condition"/>). A stored one stands in the player's own shop and isn't
/// carried. <see cref="How"/> it was got (starter, won, found, bought, drafted) and <see cref="From"/> whom or where.
/// </summary>
public sealed record Copy(int Id, string Name, string Set, bool Foil, bool Fake, int Wear, bool Stored, int Sleeve, int SleeveLeft, DateTime Got, string How, string From, int Played, int Won, string Flaw = null)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;

    /// <summary>Whether it can be shuffled into a deck as it is.</summary>
    public bool Playable => Wear < Condition.Ragged || Sleeve > 0;
}

/// <summary>A copy to be given to a player. Without a <see cref="Set"/> it is from the latest that is out and has the card. A fake without a <see cref="Flaw"/> gets any clumsy one (<see cref="Fakes"/>).</summary>
public sealed record NewCopy(string Name, string How, string From = null, string Set = null, bool Foil = false, int Wear = 0, bool Fake = false, string Flaw = null)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}

/// <summary>
/// What is done all together or not at all, within one transaction of the Magic database: <see cref="WorldStore.Together"/>
/// makes one. Throwing undoes everything. The modules are told of its deeds once it is committed.
/// </summary>
public sealed class Work(WorldStore store, SqlConnection db, SqlTransaction one)
{
    readonly List<Action> _after = [];

    /// <summary>Once the database has undone the work nothing more may be done in it: that would be done by itself and at once, and then once again when the work is done over.</summary>
    SqlTransaction One => one.Connection is null ? throw new InvalidOperationException("The database has undone the work.") : one;

    public int Execute(string sql, object of = null) => db.Execute(sql, of, One);
    public T Scalar<T>(string sql, object of = null) => db.ExecuteScalar<T>(sql, of, One);
    public T Single<T>(string sql, object of = null) => db.QuerySingleOrDefault<T>(sql, of, One);
    public IReadOnlyList<T> Query<T>(string sql, object of = null) => db.Query<T>(sql, of, One).AsList();

    /// <summary>Something to do once this is committed.</summary>
    public void After(Action act) => _after.Add(act);

    internal void Committed()
    {
        foreach (var act in _after)
            act();
    }

    /// <summary>Writes a deed in the <see cref="Ledger"/>.</summary>
    public Deed Deed(int player, string kind, string subject = null, int count = 1, object detail = null)
    {
        var json = detail is null ? null : JsonSerializer.Serialize(detail, WorldStore.Json);
        var at = Scalar<DateTime>("insert WorldDeed (PlayerId, Kind, Subject, Count, Detail, At) output inserted.At values (@player, @kind, @subject, @count, @json, sysutcdatetime())", new { player, kind, subject, count, json });
        var deed = new Deed(player, kind, subject, count, json is null ? null : JsonSerializer.Deserialize<JsonElement>(json), DateTime.SpecifyKind(at, DateTimeKind.Utc));
        store.Tell(this, deed);
        return deed;
    }

    /// <summary>Gives the player coins, or takes them, and refuses if they haven't that many.</summary>
    public void Coins(int player, int coins)
    {
        if (Execute("update WorldPlayer set Coins += @coins where PlayerId = @player and Coins + @coins >= 0", new { player, coins }) == 0)
            throw new RefusedException(coins < 0 ? "You haven\u2019t the coins for it." : "There is no such game.");
    }

    /// <summary>A line in the book of trades: which card came or went, how, and for how many coins.</summary>
    public void Note(int player, string kind, int? shop, string name, int count, int coins) =>
        Execute("insert WorldTrade (PlayerId, Kind, ShopId, Name, Count, Coins, At) values (@player, @kind, @shop, @name, @count, @coins, sysutcdatetime())", new { player, kind, shop, name, count, coins });

    const string CopyColumns = "select CopyId Id, Name, [Set], Foil, Fake, Wear, Stored, convert(int, Sleeve) Sleeve, SleeveLeft, Got, How, [From], Played, Won, Flaw from WorldCopy";

    /// <summary>Everything the player owns, the newest first, held for this work until it is done unless one only wants to look.</summary>
    public IReadOnlyList<Copy> Copies(int player, string name = null, bool hold = true)
    {
        store.Move(this, player);
        return Query<Copy>(CopyColumns + (hold ? " with (updlock)" : "") + " where PlayerId = @player and (@name is null or Name = @name) order by Got desc, CopyId desc", new { player, name });
    }

    /// <summary>
    /// Gives the player a copy, notes it as a trade and writes the deed. Returns its id; 0 for a basic land, which is free and
    /// not kept count of. The coins are only noted here: <see cref="Coins"/> moves them.
    /// </summary>
    public int Gain(int player, NewCopy card, int? shop = null, int coins = 0)
    {
        if (Starters.IsFree(card.Name))
            return 0;
        store.Move(this, player);
        var set = card.Set ?? store.Printings.Of(card.Name, Released(player));
        var from = card.From is { Length: > 100 } ? card.From[..100] : card.From;
        var id = Scalar<int>("""
            insert WorldCopy (PlayerId, Name, [Set], Foil, Fake, Flaw, Wear, How, [From], Got) output inserted.CopyId
            values (@player, @Name, @set, @Foil, @Fake, @flaw, @wear, @How, @from, sysutcdatetime())
            """, new { player, card.Name, set, card.Foil, card.Fake, flaw = card.Fake ? card.Flaw ?? Fakes.Make(Random.Shared, 0) : null, wear = Math.Clamp(card.Wear, 0, Condition.Ruined), card.How, from });
        Note(player, card.How, shop, card.Name, 1, coins);
        Deed(player, "card", card.Name, 1, new { how = card.How, set, from, foil = card.Foil, copy = id });
        return id;
    }

    /// <summary>Takes one copy from the player and notes how it went. Null if they haven't got it, and then nothing is noted.</summary>
    public Copy Take(int player, int copy, string kind, int? shop = null, int coins = 0)
    {
        store.Move(this, player);
        if (Single<Copy>(CopyColumns + " with (updlock) where PlayerId = @player and CopyId = @copy", new { player, copy }) is not { } was)
            return null;
        Execute("delete WorldCopy where PlayerId = @player and CopyId = @copy", new { player, copy });
        Note(player, kind, shop, was.Name, 1, coins);
        return was;
    }

    /// <summary>The latest set that is out in this player's game.</summary>
    public int Released(int player)
    {
        store.Move(this, player);
        return State(player, WorldStore.ReleasedKey) is { } x ? JsonSerializer.Deserialize<int>(x) : 0;
    }

    /// <summary>Brings the next set out: every shop stocks up anew. Returns it, or null when all of them are out.</summary>
    public WorldSet Release(int player)
    {
        var next = Released(player) + 1;
        if (next >= store.Printings.Sets.Count)
            return null;
        var set = store.Printings.Sets[next];
        Put(player, WorldStore.ReleasedKey, JsonSerializer.Serialize(next));
        Execute("delete WorldShop where PlayerId = @player", new { player });
        Deed(player, "release", set.Key, 1, new { set = next });
        return set;
    }

    /// <summary>
    /// Puts the calendar at another set, forward or back, for whoever is trying things out: nothing is given for it, and the way to the set after it begins
    /// anew. What lies about by what was out until now is for each module to clear away (the deed "turned"). Cards the player has are theirs, whatever set they are of.
    /// </summary>
    public WorldSet Turn(int player, int to)
    {
        if (to < 0 || to >= store.Printings.Sets.Count)
            throw new RefusedException("There is no such set.");
        var (from, set) = (Released(player), store.Printings.Sets[to]);
        if (from == to)
            return set;
        Put(player, WorldStore.ReleasedKey, JsonSerializer.Serialize(to));
        Put(player, Stir.Key, "0");
        Execute("delete WorldShop where PlayerId = @player", new { player });
        Deed(player, "turned", set.Key, 1, new { from, set = to });
        return set;
    }

    /// <summary>What was kept under a key, as json, or null.</summary>
    public string State(int player, string key) => Scalar<string>("select Json from WorldState with (updlock, holdlock) where PlayerId = @player and [Key] = @key", new { player, key });

    public void Put(int player, string key, string json)
    {
        if (Execute("update WorldState set Json = @json, At = sysutcdatetime() where PlayerId = @player and [Key] = @key", new { player, key, json }) == 0)
            Execute("insert WorldState (PlayerId, [Key], Json, At) values (@player, @key, @json, sysutcdatetime())", new { player, key, json });
    }
}
