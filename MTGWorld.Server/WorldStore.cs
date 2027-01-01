using System.Collections.Concurrent;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>A saved game: who is playing, and with what money. <see cref="DeckId"/> is the deck they carry. One not yet <see cref="Moved"/> has its cards as they were kept before each copy was a thing of its own. <see cref="UserId"/> is whose game it is (<see cref="Visitor.Games"/>), null for this computer's owner.</summary>
public sealed record WorldPlayer(int PlayerId, int Color, int Seed, int Coins, int? DeckId, DateTime Created, DateTime Played, bool Moved, int? UserId = null, int Figure = 0, bool Practice = false);

/// <summary>
/// What a duel is for, and how it went. While it is being played <see cref="Won"/> is null and <see cref="MatchId"/> is the match;
/// with neither, it came to nothing and nobody lost a card.
/// </summary>
public sealed record WorldAnte(int AnteId, int PlayerId, string Rival, string Yours, string Theirs, bool? Won, string MatchId);

/// <summary>What else is written down with an ante: which copies are played, which of them is staked, with which deck, against whom and where. <see cref="Set"/> is which set the other card is from. <see cref="Firm"/>
/// says that what is staked isn't to be drawn anew, and <see cref="RolledYours"/> and <see cref="RolledTheirs"/> how often it has been.
/// <see cref="Sat"/> says that the player has sat down to it: from then on neither the stakes nor the deck can be changed. <see cref="StandIn"/> is the card that has
/// come into the deck since for the one that was lost (<see cref="StandInModule"/>).</summary>
public sealed record Staked(IReadOnlyList<int> Copies, int? Copy, int? DeckId, string DeckName, string Foe, int Strength, string Place, IReadOnlyList<string> Worn = null, string Kind = null, string Key = null, string Set = null, bool Firm = false, int RolledYours = 0, int RolledTheirs = 0, bool Sat = false, string StandIn = null);

/// <summary>A saved deck, as the deck builder has it.</summary>
public sealed record WorldDeck(int DeckId, string Name, string Notes, DateTime Modified, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard);

/// <summary>The player asked for something that can't be done, in words for them to read.</summary>
public sealed class RefusedException(string message) : Exception(message);

/// <summary>
/// The game's own tables in the Magic database, all called World-something, beside the card definitions and the deck
/// library, which it leaves alone: the players, the cards and decks they have, what each shop has laid out for each of
/// them, what they have found, and every card that changed hands. Made on first use, the modules' with them. Whatever takes
/// from one place and adds to another does so in one <see cref="Work"/>, and each taking checks for itself that there was
/// enough to take. Its parts are by subject: cards, duels, shops, decks, and what the client keeps here.
/// </summary>
public sealed partial class WorldStore(string connectionString, Printings printings, Modules modules)
{
    const string Tables = """
        if object_id('WorldUser') is null create table WorldUser (
            UserId int identity not null constraint PK_WorldUser primary key, Name nvarchar(64) collate Latin1_General_100_CI_AS not null constraint UX_WorldUser_Name unique,
            Email nvarchar(254) collate Latin1_General_100_BIN2 null, IsOwner bit not null, IsEnabled bit not null, Created datetime2 not null, LastSignIn datetime2 null);
        if object_id('WorldPlayer') is null create table WorldPlayer (
            PlayerId int identity not null constraint PK_WorldPlayer primary key, Color tinyint not null, Seed int not null,
            Coins int not null constraint CK_WorldPlayer_Coins check (Coins >= 0), DeckId int null, Created datetime2 not null, Played datetime2 not null);
        if col_length('WorldPlayer', 'Moved') is null alter table WorldPlayer add Moved bit not null constraint DF_WorldPlayer_Moved default 0;
        if col_length('WorldUser', 'Email') is null alter table WorldUser add Email nvarchar(254) collate Latin1_General_100_BIN2 null;
        if indexproperty(object_id('WorldUser'), 'UX_WorldUser_Email', 'IndexID') is null exec('create unique index UX_WorldUser_Email on WorldUser (Email) where Email is not null');
        if col_length('WorldPlayer', 'UserId') is null alter table WorldPlayer add UserId int null constraint FK_WorldPlayer_User references WorldUser;
        if col_length('WorldPlayer', 'Figure') is null alter table WorldPlayer add Figure tinyint not null constraint DF_WorldPlayer_Figure default 0;
        if col_length('WorldPlayer', 'Practice') is null alter table WorldPlayer add Practice bit not null constraint DF_WorldPlayer_Practice default 0;
        if object_id('WorldCard') is null create table WorldCard (
            PlayerId int not null constraint FK_WorldCard_Player references WorldPlayer on delete cascade, Name nvarchar(256) not null,
            Count int not null constraint CK_WorldCard_Count check (Count > 0), Got datetime2 not null, constraint PK_WorldCard primary key (PlayerId, Name));
        if object_id('WorldCopy') is null create table WorldCopy (
            CopyId int identity not null constraint UX_WorldCopy unique, PlayerId int not null constraint FK_WorldCopy_Player references WorldPlayer on delete cascade,
            Name nvarchar(256) not null, [Set] varchar(16) not null, Foil bit not null, Fake bit not null, Wear int not null constraint CK_WorldCopy_Wear check (Wear between 0 and 100),
            Stored bit not null constraint DF_WorldCopy_Stored default 0, Sleeve tinyint not null constraint DF_WorldCopy_Sleeve default 0, SleeveLeft int not null constraint DF_WorldCopy_SleeveLeft default 0,
            Got datetime2 not null, How varchar(16) not null, [From] nvarchar(100) null, Played int not null constraint DF_WorldCopy_Played default 0, Won int not null constraint DF_WorldCopy_Won default 0,
            constraint PK_WorldCopy primary key (PlayerId, CopyId));
        if col_length('WorldCopy', 'Flaw') is null alter table WorldCopy add Flaw varchar(24) null;
        if object_id('WorldDeck') is null create table WorldDeck (
            DeckId int identity not null constraint PK_WorldDeck primary key, PlayerId int not null constraint FK_WorldDeck_Player references WorldPlayer on delete cascade,
            Name nvarchar(200) not null, Notes nvarchar(max) not null, Modified datetime2 not null, constraint UX_WorldDeck_Name unique (PlayerId, Name));
        if object_id('WorldDeckCard') is null create table WorldDeckCard (
            DeckId int not null constraint FK_WorldDeckCard_Deck references WorldDeck on delete cascade, Section tinyint not null, Position smallint not null,
            Name nvarchar(256) not null, Count int not null, constraint PK_WorldDeckCard primary key (DeckId, Section, Position));
        if object_id('WorldShop') is null create table WorldShop (
            PlayerId int not null constraint FK_WorldShop_Player references WorldPlayer on delete cascade, ShopId int not null, Grade tinyint not null, Stocked datetime2 not null,
            constraint PK_WorldShop primary key (PlayerId, ShopId));
        if object_id('WorldShelf') is null create table WorldShelf (
            WareId int identity not null constraint UX_WorldShelf unique, PlayerId int not null, ShopId int not null, Name nvarchar(256) not null,
            [Set] varchar(16) not null, Foil bit not null, Wear int not null, constraint PK_WorldShelf primary key (PlayerId, ShopId, WareId),
            constraint FK_WorldShelf_Shop foreign key (PlayerId, ShopId) references WorldShop on delete cascade);
        if object_id('WorldFound') is null create table WorldFound (
            PlayerId int not null constraint FK_WorldFound_Player references WorldPlayer on delete cascade, Place varchar(64) not null, At datetime2 not null,
            constraint PK_WorldFound primary key (PlayerId, Place));
        if object_id('WorldTrade') is null create table WorldTrade (
            TradeId int identity not null constraint PK_WorldTrade primary key, PlayerId int not null constraint FK_WorldTrade_Player references WorldPlayer on delete cascade,
            Kind varchar(16) not null, ShopId int null, Name nvarchar(256) null, Count int not null, Coins int not null, At datetime2 not null);
        if object_id('WorldAnte') is null create table WorldAnte (
            AnteId int identity not null constraint PK_WorldAnte primary key, PlayerId int not null constraint FK_WorldAnte_Player references WorldPlayer on delete cascade,
            Rival nvarchar(256) not null, Yours nvarchar(256) not null, Theirs nvarchar(256) not null, At datetime2 not null, Won bit null);
        if col_length('WorldAnte', 'MatchId') is null alter table WorldAnte add MatchId varchar(32) null;
        if col_length('WorldAnte', 'Detail') is null alter table WorldAnte add Detail nvarchar(max) null;
        if object_id('WorldDeed') is null create table WorldDeed (
            DeedId bigint identity not null constraint UX_WorldDeed unique, PlayerId int not null constraint FK_WorldDeed_Player references WorldPlayer on delete cascade,
            Kind varchar(32) not null, Subject nvarchar(256) null, Count int not null, Detail nvarchar(max) null, At datetime2 not null,
            constraint PK_WorldDeed primary key (PlayerId, Kind, DeedId));
        if object_id('WorldState') is null create table WorldState (
            PlayerId int not null constraint FK_WorldState_Player references WorldPlayer on delete cascade, [Key] varchar(32) not null, Json nvarchar(max) not null, At datetime2 not null,
            constraint PK_WorldState primary key (PlayerId, [Key]));
        """;

    /// <summary>
    /// For those tables that don't begin with their player: without it, forgetting one player reads through everybody's rows, and gets in the
    /// way of whatever else is being written. Made after the modules' tables.
    /// </summary>
    const string Indexes = """
        if indexproperty(object_id('WorldTrade'), 'IX_WorldTrade_Player', 'IndexID') is null create index IX_WorldTrade_Player on WorldTrade (PlayerId);
        if indexproperty(object_id('WorldAnte'), 'IX_WorldAnte_Player', 'IndexID') is null create index IX_WorldAnte_Player on WorldAnte (PlayerId);
        if indexproperty(object_id('WorldAnte'), 'IX_WorldAnte_Match', 'IndexID') is null create index IX_WorldAnte_Match on WorldAnte (MatchId);
        if object_id('WorldSlip') is not null and indexproperty(object_id('WorldSlip'), 'IX_WorldSlip_Player', 'IndexID') is null create index IX_WorldSlip_Player on WorldSlip (PlayerId);
        if object_id('WorldWatch') is not null and indexproperty(object_id('WorldWatch'), 'IX_WorldWatch_Player', 'IndexID') is null create index IX_WorldWatch_Player on WorldWatch (PlayerId);
        """;

    /// <summary>How json is written, here and to the client.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    readonly Lock _lock = new();
    bool _made;

    public Printings Printings => printings;

    public SqlConnection Open()
    {
        var db = new SqlConnection(connectionString);
        db.Open();
        lock (_lock)
        {
            if (!_made)
            {
                // Two servers starting at once would both find the tables missing.
                using var one = db.BeginTransaction();
                db.Execute("sp_getapplock", new { Resource = "WorldTables", LockMode = "Exclusive" }, one, commandType: System.Data.CommandType.StoredProcedure);
                db.Execute(Tables, transaction: one);
                foreach (var tables in modules.All.Select(x => x.Tables).Where(x => x is not null))
                    db.Execute(tables, transaction: one);
                db.Execute(Indexes, transaction: one);
                one.Commit();
            }
            _made = true;
        }
        return db;
    }

    /// <summary>Does something all together or, if it throws, not at all.</summary>
    public T Together<T>(Func<Work, T> work) => Again(() => Once(work));

    /// <summary>The database has undone the work without a word: a question of one value doesn't always say so.</summary>
    sealed class UndoneException(Exception inner) : Exception("The work was undone.", inner);

    /// <summary>Two players' work may get in each other's way in the database, which then undoes one of the two: that one is simply done again.</summary>
    static T Again<T>(Func<T> work, int most = 8)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                return work();
            }
            catch (Exception x) when (tries < most && (x is SqlException { Number: 1205 } or UndoneException))
            {
                Thread.Sleep(Random.Shared.Next(20, 60) * Math.Min(tries, 8));
            }
        }
    }

    /// <summary>One thing asked or written by itself, over again like any other work if the database undid it.</summary>
    T Look<T>(Func<SqlConnection, T> look, int most = 8) => Again(() =>
    {
        using var db = Open();
        return look(db);
    }, most);

    T Once<T>(Func<Work, T> work)
    {
        Work w;
        T result;
        using (var db = Open())
        {
            using var one = db.BeginTransaction();
            w = new Work(this, db, one);
            try
            {
                result = work(w);
            }
            catch (Exception x) when (one.Connection is null && x is not SqlException)
            {
                throw new UndoneException(x);
            }
            if (one.Connection is null)
                throw new UndoneException(null);
            one.Commit();
        }
        w.Committed();
        return result;
    }

    public void Together(Action<Work> work) => Together(w =>
    {
        work(w);
        return true;
    });

    /// <summary>Whether a match belongs to one of the modules.</summary>
    internal bool Claimed(string match) => modules.Keep(match);

    /// <summary>The modules do their part in a deed's own work, and hear of it once that is committed.</summary>
    internal void Tell(Work w, Deed deed)
    {
        w.After(() => modules.Tell(deed));
        modules.Join(w, deed);
    }

    /// <summary>The modules look at how a duel was left, before it is cleared away.</summary>
    internal void Over(MatchRegistry matches, MatchStatus status) => modules.Over(matches, status);

    /// <summary>Whom a challenge is really with.</summary>
    public Challenge Met(int player, Challenge with) => modules.Meet(player, with);

    public IReadOnlyList<CardValue> Values()
    {
        return Look(db => db.ExecuteScalar<int?>("select object_id('WorldCardValue')") is null
            ? throw new InvalidOperationException("The cards have no prices yet: run tools/world/card_values.py --write")
            : db.Query<CardValue>("select Name, convert(int, Rarity) Rarity, Strength, Price, Joke from WorldCardValue").ToList());
    }

    const string PlayerRow = "select PlayerId, convert(int, Color) Color, Seed, Coins, DeckId, Created, Played, Moved, UserId, convert(int, Figure) Figure, Practice from WorldPlayer";

    const string TheirOwn = "(UserId = @Games or UserId is null and @Games is null)";

    /// <summary>The games of one visitor, the one played last first.</summary>
    public IReadOnlyList<WorldPlayer> Players(Visitor who)
    {
        return Look(db => db.Query<WorldPlayer>($"{PlayerRow} where {TheirOwn} and Practice = 0 order by Played desc", new { who.Games }).ToList());
    }

    /// <summary>Whether there is such a game and it is theirs.</summary>
    public bool Owns(Visitor who, int player) =>
        Look(db => db.ExecuteScalar<int>($"select count(*) from WorldPlayer where PlayerId = @player and {TheirOwn}", new { player, who.Games })) == 1;

    /// <summary>In whose game a match is being played, or was as long as it is known what for; or null.</summary>
    public int? Whose(string match) => Ante(match)?.PlayerId ?? modules.Whose(match);

    public WorldPlayer Player(int id)
    {
        return Look(db => db.QuerySingleOrDefault<WorldPlayer>(PlayerRow + " where PlayerId = @id", new { id }));
    }

    /// <summary>A new game, with only the first set out: the player, their starting deck, saved and owned, and the cards that came with it.</summary>
    public WorldPlayer Begin(int color, int seed, int coins, string deckName, IReadOnlyList<DeckEntry> deck, IReadOnlyList<NewCopy> cards, Visitor who = null, int figure = 0) => Together(w =>
    {
        var id = w.Scalar<int>("insert WorldPlayer (Color, Seed, Coins, Created, Played, Moved, UserId, Figure) output inserted.PlayerId values (@color, @seed, @coins, sysutcdatetime(), sysutcdatetime(), 1, @Games, @figure)", new { color, seed, coins, who?.Games, figure });
        w.Put(id, ReleasedKey, "0");
        foreach (var x in cards)
            w.Gain(id, x);
        var deckId = Write(w, id, null, deckName, "", deck, []);
        w.Execute("update WorldPlayer set DeckId = @deckId where PlayerId = @id", new { id, deckId });
        return w.Single<WorldPlayer>(PlayerRow + " where PlayerId = @id", new { id });
    });

    /// <summary>
    /// Whoever it is that a visitor drafts as from the menu, without a game: a player like any other, whom the list of games leaves out, and with every set
    /// out. Drafts of games that were thrown away are kept with them too (<see cref="End"/>). There is one for each visitor, made when it is first asked for.
    /// </summary>
    /// <param name="latest">The place of the latest set of all.</param>
    public WorldPlayer Practice(Visitor who, int latest) => Together(w =>
    {
        var id = w.Scalar<int>(Practicing + " select @to;", new { user = who.Games });
        if (w.Released(id) != latest)
            w.Put(id, ReleasedKey, latest.ToString());
        return w.Single<WorldPlayer>(PlayerRow + " where PlayerId = @id", new { id });
    });

    /// <summary>Sets @to to the practice player of @user, who is made if there is none yet.</summary>
    const string Practicing = """
        declare @to int = (select top 1 PlayerId from WorldPlayer with (updlock, holdlock) where Practice = 1 and (UserId = @user or UserId is null and @user is null) order by PlayerId);
        if @to is null begin
            insert WorldPlayer (Color, Seed, Coins, Created, Played, Moved, UserId, Practice) values (4, 0, 0, sysutcdatetime(), sysutcdatetime(), 1, @user, 1);
            set @to = scope_identity();
        end
        """;

    /// <summary>What the player looks like from now on.</summary>
    public void Dress(int id, int figure) => Look(db => db.Execute("update WorldPlayer set Figure = @figure where PlayerId = @id", new { id, figure }));

    public void Touch(int id)
    {
        Look(db => db.Execute("update WorldPlayer set Played = sysutcdatetime() where PlayerId = @id", new { id }));
    }

    /// <remarks>To take a player's rows out of every table the database locks those beside them as well, which are other players'. So games are
    /// ended one at a time, and whenever that gets in the way of somebody who is playing it is this that gives way and is done again.</remarks>
    /// <param name="drafts">Whether its drafts are kept all the same, for their player to look back on: then they go to whom that visitor drafts as from the menu.</param>
    public bool End(int id, bool drafts = false) => Look(db => db.ExecuteScalar<int>($"""
        set xact_abort on; set deadlock_priority low;
        begin tran;
        exec sp_getapplock @Resource = 'WorldPlayer.End', @LockMode = 'Exclusive', @LockTimeout = 30000;
        if @drafts = 1 and exists (select 1 from WorldDraft where PlayerId = @id) and exists (select 1 from WorldPlayer where PlayerId = @id and Practice = 0) begin
            declare @user int = (select UserId from WorldPlayer where PlayerId = @id);
            {Practicing}
            update WorldDraft set PlayerId = @to, Closed = 1, MatchId = null, Game = (select Name from WorldSave where PlayerId = @id) where PlayerId = @id;
        end
        delete WorldPlayer where PlayerId = @id;
        declare @gone int = @@rowcount;
        commit;
        set deadlock_priority normal; set xact_abort off;
        select @gone;
        """, new { id, drafts }), most: 40) > 0;

    /// <summary>Coins from nowhere: for whoever is working on the game.</summary>
    public void Grant(int player, int coins) => Together(w =>
    {
        w.Coins(player, coins);
        w.Note(player, "granted", null, null, 0, coins);
    });

    /// <summary>The key under which it is kept which set is out. Only the server writes it.</summary>
    public const string ReleasedKey = "released";

    /// <summary>Everything kept for a player, by key.</summary>
    public Dictionary<string, JsonElement> State(int player) =>
        Together(w => w.Query<(string Key, string Json)>("select [Key], Json from WorldState where PlayerId = @player", new { player })).ToDictionary(x => x.Key, x => JsonSerializer.Deserialize<JsonElement>(x.Json));

    readonly ConcurrentDictionary<int, bool> _moved = [];

    /// <summary>
    /// A game begun when a player's cards were only counted: each becomes a copy of its own, once, with as much of its story as the
    /// book of trades tells, and what was done till then goes in the ledger. Such a game keeps every set it could have had cards
    /// of by its creatures, up to Ice Age. The old table is left as it was.
    /// </summary>
    internal void Move(Work w, int player)
    {
        if (_moved.ContainsKey(player))
            return;
        if (w.Execute("update WorldPlayer set Moved = 1 where PlayerId = @player and Moved = 0", new { player }) > 0)
        {
            w.Put(player, ReleasedKey, OldGames.ToString());
            var got = w.Query<(string Name, string Kind, int Count, DateTime At)>("select Name, Kind, Count, At from WorldTrade where PlayerId = @player and Kind in ('starter', 'won', 'found', 'bought') order by TradeId desc", new { player })
                .SelectMany(x => Enumerable.Repeat(x, x.Count)).ToLookup(x => x.Name);
            var cards = w.Query<(string Name, int Count, DateTime Got)>("select Name, Count, Got from WorldCard where PlayerId = @player", new { player });
            var copies = cards.SelectMany(x => Enumerable.Range(0, x.Count).Select(n => (x.Name, Got: got[x.Name].Skip(n).Select(t => (t.Kind, t.At)).FirstOrDefault((Kind: "starter", At: x.Got)))))
                .Select(x => new { player, x.Name, Set = printings.Of(x.Name, OldGames), x.Got.Kind, x.Got.At }).ToList();
            w.Execute("insert WorldCopy (PlayerId, Name, [Set], Foil, Fake, Wear, How, Got) values (@player, @Name, @Set, 0, 0, 0, @Kind, @At)", copies);
            w.Execute("insert WorldDeed (PlayerId, Kind, Subject, Count, Detail, At) values (@player, 'card', @Name, 1, @detail, @At)",
                copies.Select(x => new { player, x.Name, detail = JsonSerializer.Serialize(new { how = x.Kind, set = x.Set }, Json), x.At }));
            w.Execute("""
                insert WorldDeed (PlayerId, Kind, Subject, Count, Detail, At)
                select PlayerId, 'duel', Rival, 1, concat('{"won":', iif(Won = 1, 'true', 'false'), ',"card":"', string_escape(iif(Won = 1, Theirs, Yours), 'json'), '"}'), At from WorldAnte where PlayerId = @player and Won is not null
                """, new { player });
            // The shops' old shelves only counted cards too: they are stocked anew.
            w.Execute("delete WorldShop where PlayerId = @player", new { player });
        }
        w.After(() => _moved.TryAdd(player, true));
    }

    /// <summary>The latest set that is out in games begun before sets came out one by one: Ice Age.</summary>
    const int OldGames = 6;
}
