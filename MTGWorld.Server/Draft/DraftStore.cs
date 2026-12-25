using Dapper;
using Microsoft.Data.SqlClient;

namespace MTGWorld.Server;

/// <summary>
/// What packs and drafts need of the rest of the game: how far the calendar is, and the player's coins and cards. This and
/// <see cref="IDeal"/> are all that ties them to it (Wiring.cs).
/// </summary>
public interface IHoldings
{
    /// <summary>The index of the latest set that is out for the player.</summary>
    int Released(int player);
    int Coins(int player);
    /// <summary>The names of the cards they have.</summary>
    IReadOnlySet<string> Names(int player);
    /// <summary>Does something within one transaction, all of it or nothing: a card can't be given twice, nor a fee be paid for nothing.</summary>
    T Together<T>(Func<IDeal, T> work);
}

/// <summary>What is done together: with the database, and with the player's coins and cards.</summary>
public interface IDeal
{
    SqlConnection Db { get; }
    SqlTransaction Transaction { get; }
    /// <summary>Takes coins, or refuses.</summary>
    void Pay(int player, int coins, string kind);
    /// <summary>Gives cards, each of its set and perhaps a foil, and coins. <paramref name="kind"/> is "pack", "drafted" or "prize", and <paramref name="from"/> where.</summary>
    void Receive(int player, IReadOnlyList<PackCard> cards, int coins, string kind, string from);
    /// <summary>Writes down that something was done, for the statistics: "draft", with the set, once a place is settled, and "opened", a pack of a set.</summary>
    void Done(int player, string kind, string set, object detail);
}

public sealed record WorldPackRow(int PackId, string SetCode);
public sealed record WorldDraftRow(int DraftId, int PlayerId, string State, int Version);

/// <summary>The packs not opened yet and the drafts, in tables of their own: WorldPack and WorldDraft.</summary>
public sealed class DraftStore(IHoldings holdings)
{
    public const string Tables = """
        if object_id('WorldPack') is null create table WorldPack (
            PackId int identity not null constraint PK_WorldPack primary key, PlayerId int not null constraint FK_WorldPack_Player references WorldPlayer on delete cascade,
            SetCode varchar(8) not null, Source varchar(16) not null, At datetime2 not null, Opened datetime2 null, index IX_WorldPack_Player (PlayerId));
        if object_id('WorldDraft') is null create table WorldDraft (
            DraftId int identity not null constraint PK_WorldDraft primary key, PlayerId int not null constraint FK_WorldDraft_Player references WorldPlayer on delete cascade,
            SetCode varchar(8) not null, Town nvarchar(100) not null, Phase varchar(12) not null, Place tinyint null, MatchId varchar(32) null, State nvarchar(max) not null,
            Version int not null, Closed bit not null, Began datetime2 not null, Changed datetime2 not null, index IX_WorldDraft_Player (PlayerId));
        """;

    public IReadOnlyList<WorldPackRow> Packs(int player) =>
        holdings.Together(w => w.Db.Query<WorldPackRow>("select PackId, SetCode from WorldPack where PlayerId = @player and Opened is null order by PackId", new { player }, w.Transaction).ToList());

    public static void AddPacks(IDeal w, int player, string set, int count, string source)
    {
        for (var n = 0; n < count; n++)
            w.Db.Execute("insert WorldPack (PlayerId, SetCode, Source, At) values (@player, @set, @source, sysutcdatetime())", new { player, set, source }, w.Transaction);
    }

    /// <summary>Marks a pack opened, once only: its set, or null where there was no such pack to open.</summary>
    public static string OpenPack(IDeal w, int player, int pack) =>
        w.Db.QuerySingleOrDefault<string>("update WorldPack set Opened = sysutcdatetime() output inserted.SetCode where PackId = @pack and PlayerId = @player and Opened is null", new { player, pack }, w.Transaction);

    /// <summary>The draft the player is in or hasn't shut the door on, or null.</summary>
    public WorldDraftRow Current(int player) =>
        holdings.Together(w => w.Db.QueryFirstOrDefault<WorldDraftRow>("select top 1 DraftId, PlayerId, State, Version from WorldDraft where PlayerId = @player and Closed = 0 order by DraftId desc", new { player }, w.Transaction));

    /// <summary>Whose draft a match belongs to, or null.</summary>
    public int? PlayerOf(string match) =>
        holdings.Together(w => w.Db.QueryFirstOrDefault<int?>("select PlayerId from WorldDraft where MatchId = @match and Closed = 0", new { match }, w.Transaction));

    public static int Insert(IDeal w, int player, Draft draft) => w.Db.ExecuteScalar<int>("""
        insert WorldDraft (PlayerId, SetCode, Town, Phase, State, Version, Closed, Began, Changed) output inserted.DraftId
        values (@player, @Set, @Town, @Phase, @state, 1, 0, sysutcdatetime(), sysutcdatetime())
        """, new { player, draft.Set, draft.Town, draft.Phase, state = draft.Save() }, w.Transaction);

    /// <summary>Saves a draft as it has become. Refuses where someone else has saved it since it was read: another server on the same database.</summary>
    public static void Update(IDeal w, WorldDraftRow row, Draft draft, bool closed)
    {
        if (w.Db.Execute("""
            update WorldDraft set Phase = @Phase, Place = @Place, MatchId = @Match, State = @state, Version += 1, Closed = @closed, Changed = sysutcdatetime()
            where DraftId = @DraftId and Version = @Version
            """, new { draft.Phase, draft.Place, draft.Match, state = draft.Save(), closed, row.DraftId, row.Version }, w.Transaction) == 0)
            throw new RefusedException("The draft has moved on. Have another look.");
    }
}
