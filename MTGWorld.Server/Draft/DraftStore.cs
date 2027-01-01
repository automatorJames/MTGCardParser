namespace MTGWorld.Server;

public sealed record WorldPackRow(int PackId, string SetCode);
public sealed record WorldDraftRow(int DraftId, int PlayerId, string State, int Version);

/// <summary>The packs not opened yet and the drafts, in tables of their own: WorldPack and WorldDraft.</summary>
public sealed class DraftStore(WorldStore store)
{
    public const string Tables = """
        if object_id('WorldPack') is null create table WorldPack (
            PackId int identity not null constraint PK_WorldPack primary key, PlayerId int not null constraint FK_WorldPack_Player references WorldPlayer on delete cascade,
            SetCode varchar(8) not null, Source varchar(16) not null, At datetime2 not null, Opened datetime2 null, index IX_WorldPack_Player (PlayerId));
        if object_id('WorldDraft') is null create table WorldDraft (
            DraftId int identity not null constraint PK_WorldDraft primary key, PlayerId int not null constraint FK_WorldDraft_Player references WorldPlayer on delete cascade,
            SetCode varchar(8) not null, Town nvarchar(100) not null, Phase varchar(12) not null, Place tinyint null, MatchId varchar(32) null, State nvarchar(max) not null,
            Version int not null, Closed bit not null, Began datetime2 not null, Changed datetime2 not null, index IX_WorldDraft_Player (PlayerId));
        if col_length('WorldDraft', 'Game') is null alter table WorldDraft add Game nvarchar(40) null;
        if object_id('WorldDraftGame') is null create table WorldDraftGame (
            GameId int identity not null constraint PK_WorldDraftGame primary key, DraftId int not null constraint FK_WorldDraftGame_Draft references WorldDraft on delete cascade,
            Round tinyint not null, MatchId varchar(32) not null, Game tinyint not null, Foe nvarchar(100) not null, Won bit null, Reason nvarchar(400) not null, Turns int not null,
            LogFile varchar(160) not null, At datetime2 not null, constraint UX_WorldDraftGame unique (DraftId, MatchId, Game));
        """;

    public IReadOnlyList<WorldPackRow> Packs(int player) =>
        store.Together(w => w.Query<WorldPackRow>("select PackId, SetCode from WorldPack where PlayerId = @player and Opened is null order by PackId", new { player }));

    public static void AddPacks(Work w, int player, string set, int count, string source)
    {
        for (var n = 0; n < count; n++)
            w.Execute("insert WorldPack (PlayerId, SetCode, Source, At) values (@player, @set, @source, sysutcdatetime())", new { player, set, source });
    }

    /// <summary>Marks a pack opened, once only: its set, or null where there was no such pack to open.</summary>
    public static string OpenPack(Work w, int player, int pack) =>
        w.Single<string>("update WorldPack set Opened = sysutcdatetime() output inserted.SetCode where PackId = @pack and PlayerId = @player and Opened is null", new { player, pack });

    /// <summary>The draft the player is in or hasn't shut the door on, or null.</summary>
    public WorldDraftRow Current(int player) =>
        store.Together(w => w.Single<WorldDraftRow>("select top 1 DraftId, PlayerId, State, Version from WorldDraft where PlayerId = @player and Closed = 0 order by DraftId desc", new { player }));

    /// <summary>Whose draft a match belongs to, or null.</summary>
    public int? PlayerOf(string match) =>
        store.Together(w => w.Single<int?>("select top 1 PlayerId from WorldDraft where MatchId = @match and Closed = 0", new { match }));

    public static int Insert(Work w, int player, Draft draft) => w.Scalar<int>("""
        insert WorldDraft (PlayerId, SetCode, Town, Phase, State, Version, Closed, Began, Changed) output inserted.DraftId
        values (@player, @Set, @Town, @Phase, @state, 1, 0, sysutcdatetime(), sysutcdatetime())
        """, new { player, draft.Set, draft.Town, draft.Phase, state = draft.Save() });

    /// <summary>Writes down the games of a match of the player's, each once however often it is told.</summary>
    public static void AddGames(Work w, int draft, int round, string match, string foe, IReadOnlyList<MTGDuel.Server.Play.GameResult> games)
    {
        foreach (var x in games)
            w.Execute("""
                insert WorldDraftGame (DraftId, Round, MatchId, Game, Foe, Won, Reason, Turns, LogFile, At) select @draft, @round, @match, @GameNumber, @foe, @won, @reason, @Turns, @file, sysutcdatetime()
                where not exists (select 1 from WorldDraftGame with (updlock, holdlock) where DraftId = @draft and MatchId = @match and Game = @GameNumber)
                """, new { draft, round, match, x.GameNumber, foe, won = x.WinnerSeat is { } seat ? seat == 0 : (bool?)null, reason = x.Reason is { Length: > 400 } much ? much[..400] : x.Reason ?? "", x.Turns, file = Path.GetFileName(x.LogPath) });
    }

    /// <summary>Saves a draft as it has become. Refuses where someone else has saved it since it was read: another server on the same database.</summary>
    public static void Update(Work w, WorldDraftRow row, Draft draft, bool closed)
    {
        if (w.Execute("""
            update WorldDraft set Phase = @Phase, Place = @Place, MatchId = @Match, State = @state, Version += 1, Closed = @closed, Changed = sysutcdatetime()
            where DraftId = @DraftId and Version = @Version
            """, new { draft.Phase, draft.Place, draft.Match, state = draft.Save(), closed, row.DraftId, row.Version }) == 0)
            throw new RefusedException("The draft has moved on. Have another look.");
    }
}
