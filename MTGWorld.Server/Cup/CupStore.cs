namespace MTGWorld.Server;

public sealed record WorldCupRow(int CupId, int PlayerId, string State, int Version);

/// <summary>The constructed tournaments, in a table of their own: WorldCup.</summary>
public sealed class CupStore(WorldStore store)
{
    public const string Tables = """
        if object_id('WorldCup') is null create table WorldCup (
            CupId int identity not null constraint PK_WorldCup primary key, PlayerId int not null constraint FK_WorldCup_Player references WorldPlayer on delete cascade,
            TownId int not null, Day int not null, Town nvarchar(100) not null, Released int not null, Phase varchar(12) not null, Place tinyint null, MatchId varchar(32) null,
            State nvarchar(max) not null, Version int not null, Closed bit not null, Began datetime2 not null, Changed datetime2 not null,
            constraint UQ_WorldCup unique (PlayerId, TownId, Day), index IX_WorldCup_Match (MatchId));
        """;

    /// <summary>The tournament the player is in or hasn't shut the door on, or null.</summary>
    public WorldCupRow Current(int player) =>
        store.Together(w => w.Single<WorldCupRow>("select top 1 CupId, PlayerId, State, Version from WorldCup where PlayerId = @player and Closed = 0 order by CupId desc", new { player }));

    /// <summary>Whose tournament a match belongs to, or null.</summary>
    public int? PlayerOf(string match) =>
        store.Together(w => w.Single<int?>("select top 1 PlayerId from WorldCup where MatchId = @match and Closed = 0", new { match }));

    /// <summary>Whether the player has been in a town's tournament of that day already, or of a later one, if their clock has gone back.</summary>
    public static bool Entered(Work w, int player, int town, int day) =>
        w.Scalar<int>("select count(*) from WorldCup with (updlock, holdlock) where PlayerId = @player and TownId = @town and Day >= @day", new { player, town, day }) > 0;

    public static int Insert(Work w, int player, Cup cup) => w.Scalar<int>("""
        insert WorldCup (PlayerId, TownId, Day, Town, Released, Phase, State, Version, Closed, Began, Changed) output inserted.CupId
        values (@player, @TownId, @Day, @Town, @Released, @Phase, @state, 1, 0, sysutcdatetime(), sysutcdatetime())
        """, new { player, cup.TownId, cup.Day, cup.Town, cup.Released, cup.Phase, state = cup.Save() });

    /// <summary>Saves a tournament as it has become. Refuses where someone else has saved it since it was read: another server on the same database.</summary>
    public static void Update(Work w, WorldCupRow row, Cup cup, bool closed)
    {
        if (w.Execute("""
            update WorldCup set Phase = @Phase, Place = @Place, MatchId = @Match, State = @state, Version += 1, Closed = @closed, Changed = sysutcdatetime()
            where CupId = @CupId and Version = @Version
            """, new { cup.Phase, cup.Place, cup.Match, state = cup.Save(), closed, row.CupId, row.Version }) == 0)
            throw new RefusedException("The tournament has moved on. Have another look.");
    }
}
