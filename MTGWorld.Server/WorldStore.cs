using Dapper;
using Microsoft.Data.SqlClient;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A saved game: who is playing, and with what money. <see cref="DeckId"/> is the deck they carry.</summary>
public sealed record WorldPlayer(int PlayerId, int Color, int Seed, int Coins, int? DeckId, DateTime Created, DateTime Played);

/// <summary>
/// What a duel is for, and how it went. While it is being played <see cref="Won"/> is null and <see cref="MatchId"/> is the match;
/// with neither, it came to nothing and nobody lost a card.
/// </summary>
public sealed record WorldAnte(int AnteId, int PlayerId, string Rival, string Yours, string Theirs, bool? Won, string MatchId);

/// <summary>A saved deck, as the deck builder has it.</summary>
public sealed record WorldDeck(int DeckId, string Name, string Notes, DateTime Modified, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard);

/// <summary>The player asked for something that can't be done, in words for them to read.</summary>
public sealed class RefusedException(string message) : Exception(message);

/// <summary>
/// The game's own tables in the Magic database, all called World-something, beside the card definitions and the deck
/// library, which it leaves alone: the players, the cards and decks they have, what each shop has laid out for each of
/// them, what they have found, and every card that changed hands. Made on first use. Whatever takes from one place and
/// adds to another does so in one transaction, and each taking checks for itself that there was enough to take.
/// </summary>
public sealed class WorldStore(string connectionString)
{
    const string Tables = """
        if object_id('WorldPlayer') is null create table WorldPlayer (
            PlayerId int identity not null constraint PK_WorldPlayer primary key, Color tinyint not null, Seed int not null,
            Coins int not null constraint CK_WorldPlayer_Coins check (Coins >= 0), DeckId int null, Created datetime2 not null, Played datetime2 not null);
        if object_id('WorldCard') is null create table WorldCard (
            PlayerId int not null constraint FK_WorldCard_Player references WorldPlayer on delete cascade, Name nvarchar(256) not null,
            Count int not null constraint CK_WorldCard_Count check (Count > 0), Got datetime2 not null, constraint PK_WorldCard primary key (PlayerId, Name));
        if object_id('WorldDeck') is null create table WorldDeck (
            DeckId int identity not null constraint PK_WorldDeck primary key, PlayerId int not null constraint FK_WorldDeck_Player references WorldPlayer on delete cascade,
            Name nvarchar(200) not null, Notes nvarchar(max) not null, Modified datetime2 not null, constraint UX_WorldDeck_Name unique (PlayerId, Name));
        if object_id('WorldDeckCard') is null create table WorldDeckCard (
            DeckId int not null constraint FK_WorldDeckCard_Deck references WorldDeck on delete cascade, Section tinyint not null, Position smallint not null,
            Name nvarchar(256) not null, Count int not null, constraint PK_WorldDeckCard primary key (DeckId, Section, Position));
        if object_id('WorldShop') is null create table WorldShop (
            PlayerId int not null constraint FK_WorldShop_Player references WorldPlayer on delete cascade, ShopId int not null, Grade tinyint not null, Stocked datetime2 not null,
            constraint PK_WorldShop primary key (PlayerId, ShopId));
        if object_id('WorldShopCard') is null create table WorldShopCard (
            PlayerId int not null, ShopId int not null, Name nvarchar(256) not null, Count int not null constraint CK_WorldShopCard_Count check (Count > 0),
            constraint PK_WorldShopCard primary key (PlayerId, ShopId, Name), constraint FK_WorldShopCard_Shop foreign key (PlayerId, ShopId) references WorldShop on delete cascade);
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
        """;

    readonly Lock _lock = new();
    bool _made;

    SqlConnection Open()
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
                one.Commit();
            }
            _made = true;
        }
        return db;
    }

    T Together<T>(Func<SqlConnection, SqlTransaction, T> work)
    {
        using var db = Open();
        using var one = db.BeginTransaction();
        var result = work(db, one);
        one.Commit();
        return result;
    }

    public IReadOnlyList<CardValue> Values()
    {
        using var db = Open();
        return db.ExecuteScalar<int?>("select object_id('WorldCardValue')") is null
            ? throw new InvalidOperationException("The cards have no prices yet: run tools/world/card_values.py --write")
            : db.Query<CardValue>("select Name, convert(int, Rarity) Rarity, Strength, Price, Joke from WorldCardValue").ToList();
    }

    const string PlayerRow = "select PlayerId, convert(int, Color) Color, Seed, Coins, DeckId, Created, Played from WorldPlayer";

    public IReadOnlyList<WorldPlayer> Players()
    {
        using var db = Open();
        return db.Query<WorldPlayer>(PlayerRow + " order by Played desc").ToList();
    }

    public WorldPlayer Player(int id)
    {
        using var db = Open();
        return db.QuerySingleOrDefault<WorldPlayer>(PlayerRow + " where PlayerId = @id", new { id });
    }

    /// <summary>A new game: the player, their starting deck, saved and owned, and the cards that came with it.</summary>
    public WorldPlayer Begin(int color, int seed, int coins, string deckName, IReadOnlyList<DeckEntry> deck, IReadOnlyList<string> extras) => Together((db, one) =>
    {
        var id = db.ExecuteScalar<int>("insert WorldPlayer (Color, Seed, Coins, Created, Played) output inserted.PlayerId values (@color, @seed, @coins, sysutcdatetime(), sysutcdatetime())", new { color, seed, coins }, one);
        foreach (var x in deck.Where(x => !Starters.IsFree(x.Name)))
            Gain(db, one, id, x.Name, x.Count, "starter");
        foreach (var name in extras)
            Gain(db, one, id, name, 1, "starter");
        var deckId = Write(db, one, id, null, deckName, "", deck, []);
        db.Execute("update WorldPlayer set DeckId = @deckId where PlayerId = @id", new { id, deckId }, one);
        return db.QuerySingle<WorldPlayer>(PlayerRow + " where PlayerId = @id", new { id }, one);
    });

    public void Touch(int id)
    {
        using var db = Open();
        db.Execute("update WorldPlayer set Played = sysutcdatetime() where PlayerId = @id", new { id });
    }

    public bool End(int id)
    {
        using var db = Open();
        return db.Execute("delete WorldPlayer where PlayerId = @id", new { id }) > 0;
    }

    public IReadOnlyList<StockCard> Cards(int player)
    {
        using var db = Open();
        // The newest first.
        return db.Query<StockCard>("select Name, Count from WorldCard where PlayerId = @player order by Got desc, Name", new { player }).ToList();
    }

    static void Gain(SqlConnection db, SqlTransaction one, int player, string name, int count, string kind, int? shop = null, int coins = 0)
    {
        if (db.Execute("update WorldCard set Count += @count, Got = sysutcdatetime() where PlayerId = @player and Name = @name", new { player, name, count }, one) == 0)
            db.Execute("insert WorldCard (PlayerId, Name, Count, Got) values (@player, @name, @count, sysutcdatetime())", new { player, name, count }, one);
        Note(db, one, player, kind, shop, name, count, coins);
    }

    static void Note(SqlConnection db, SqlTransaction one, int player, string kind, int? shop, string name, int count, int coins) =>
        db.Execute("insert WorldTrade (PlayerId, Kind, ShopId, Name, Count, Coins, At) values (@player, @kind, @shop, @name, @count, @coins, sysutcdatetime())", new { player, kind, shop, name, count, coins }, one);

    /// <summary>Takes from a pile, which goes when there is nothing left of it; false when there wasn't enough. <paramref name="where"/> names the one pile.</summary>
    static bool Take(SqlConnection db, SqlTransaction one, string table, string where, object of) =>
        db.Execute($"delete {table} where {where} and Count = @count", of, one) > 0 || db.Execute($"update {table} set Count -= @count where {where} and Count > @count", of, one) > 0;

    /// <summary>Coins from nowhere: for whoever is working on the game.</summary>
    public void Grant(int player, int coins) => Together((db, one) =>
    {
        db.Execute("update WorldPlayer set Coins += @coins where PlayerId = @player", new { player, coins }, one);
        Note(db, one, player, "granted", null, null, 0, coins);
        return true;
    });

    /// <summary>Something found, once only if it has a place it was found in: false when that place was emptied before.</summary>
    public bool Find(int player, string place, string card, int coins) => Together((db, one) =>
    {
        if (place is not null && db.Execute("insert WorldFound (PlayerId, Place, At) select @player, @place, sysutcdatetime() where not exists (select 1 from WorldFound with (updlock, holdlock) where PlayerId = @player and Place = @place)", new { player, place }, one) == 0)
            return false;
        db.Execute("update WorldPlayer set Coins += @coins where PlayerId = @player", new { player, coins }, one);
        Gain(db, one, player, card, 1, "found", null, coins);
        return true;
    });

    /// <summary>Writes down what a duel is for, and which match it is. Nothing changes hands until it is settled.</summary>
    public int Stake(int player, string rival, string yours, string theirs, string match = null)
    {
        using var db = Open();
        return db.ExecuteScalar<int>("insert WorldAnte (PlayerId, Rival, Yours, Theirs, At, MatchId) output inserted.AnteId values (@player, @rival, @yours, @theirs, sysutcdatetime(), @match)", new { player, rival, yours, theirs, match });
    }

    const string AnteColumns = "select AnteId, PlayerId, Rival, Yours, Theirs, Won, MatchId from WorldAnte";

    public WorldAnte Ante(int player, int id)
    {
        using var db = Open();
        return db.QuerySingleOrDefault<WorldAnte>(AnteColumns + " where AnteId = @id and PlayerId = @player", new { player, id });
    }

    /// <summary>What a match is played for, or null if it is for nothing.</summary>
    public WorldAnte Ante(string match)
    {
        using var db = Open();
        return db.QuerySingleOrDefault<WorldAnte>(AnteColumns + " where MatchId = @match", new { match });
    }

    /// <summary>The duel the player is in the middle of, if any.</summary>
    public WorldAnte Playing(int player)
    {
        using var db = Open();
        return db.QueryFirstOrDefault<WorldAnte>(AnteColumns + " where PlayerId = @player and Won is null and MatchId is not null order by AnteId desc", new { player });
    }

    /// <summary>A duel that came to nothing: both keep their cards.</summary>
    public void Void(int ante)
    {
        using var db = Open();
        db.Execute("update WorldAnte set MatchId = null where AnteId = @ante and Won is null", new { ante });
    }

    sealed record AnteRow(string Yours, string Theirs);

    /// <summary>The duel is over: the winner takes the other's card. Once only; false where it was settled before, or was never this player's.</summary>
    public bool Settle(int player, int ante, bool won) => Together((db, one) =>
    {
        var row = db.QuerySingleOrDefault<AnteRow>("update WorldAnte set Won = @won output inserted.Yours, inserted.Theirs where AnteId = @ante and PlayerId = @player and Won is null", new { player, ante, won }, one);
        if (row is null)
            return false;
        // A free land is anyone's.
        if (won && !Starters.IsFree(row.Theirs))
            Gain(db, one, player, row.Theirs, 1, "won");
        // It may have been sold since, by someone who saw it coming; there is no taking what isn't there.
        else if (!won && !Starters.IsFree(row.Yours) && Take(db, one, "WorldCard", "PlayerId = @player and Name = @name", new { player, name = row.Yours, count = 1 }))
            Note(db, one, player, "lost", null, row.Yours, 1, 0);
        return true;
    });

    /// <summary>What a shop has laid out for this player, and when; it is stocked anew by <paramref name="stock"/> if that was too long ago, or never.</summary>
    public (IReadOnlyList<StockCard> Cards, DateTime Stocked) Shop(int player, int shop, int grade, TimeSpan lasts, Func<IReadOnlyList<StockCard>> stock) => Together((db, one) =>
    {
        var when = db.QuerySingleOrDefault<DateTime?>("select Stocked from WorldShop with (updlock, holdlock) where PlayerId = @player and ShopId = @shop", new { player, shop }, one);
        if (when is null || DateTime.UtcNow - when > lasts)
        {
            db.Execute("delete WorldShop where PlayerId = @player and ShopId = @shop", new { player, shop }, one);
            when = db.ExecuteScalar<DateTime>("insert WorldShop (PlayerId, ShopId, Grade, Stocked) output inserted.Stocked values (@player, @shop, @grade, sysutcdatetime())", new { player, shop, grade }, one);
            db.Execute("insert WorldShopCard (PlayerId, ShopId, Name, Count) values (@player, @shop, @Name, @Count)", stock().Select(x => new { player, shop, x.Name, x.Count }), one);
        }
        IReadOnlyList<StockCard> cards = db.Query<StockCard>("select Name, Count from WorldShopCard where PlayerId = @player and ShopId = @shop", new { player, shop }, one).ToList();
        return (cards, DateTime.SpecifyKind(when.Value, DateTimeKind.Utc));
    });

    /// <summary>What grade a shop the player has been to is, or null for one they haven't.</summary>
    public int? Grade(int player, int shop)
    {
        using var db = Open();
        return db.ExecuteScalar<int?>("select convert(int, Grade) from WorldShop where PlayerId = @player and ShopId = @shop", new { player, shop });
    }

    public void Buy(int player, int shop, string name, int price) => Together((db, one) =>
    {
        if (!Take(db, one, "WorldShopCard", "PlayerId = @player and ShopId = @shop and Name = @name", new { player, shop, name, count = 1 }))
            throw new RefusedException("That one is gone.");
        if (db.Execute("update WorldPlayer set Coins -= @price where PlayerId = @player and Coins >= @price", new { player, price }, one) == 0)
            throw new RefusedException("You haven\u2019t the coins for it.");
        Gain(db, one, player, name, 1, "bought", shop, -price);
        return true;
    });

    /// <summary>Sells copies to a shop, which lays them out with the rest. Those the carried deck needs aren't for sale.</summary>
    public void Sell(int player, int shop, string name, int count, int price) => Together((db, one) =>
    {
        var needed = db.ExecuteScalar<int>("select isnull(sum(c.Count), 0) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Name = @name", new { player, name }, one);
        var owned = db.ExecuteScalar<int>("select isnull(sum(Count), 0) from WorldCard with (updlock, holdlock) where PlayerId = @player and Name = @name", new { player, name }, one);
        if (owned < count)
            throw new RefusedException("You haven\u2019t that many.");
        if (owned - count < needed)
            throw new RefusedException("Your deck needs it. Take it out of the deck first.");
        Take(db, one, "WorldCard", "PlayerId = @player and Name = @name", new { player, name, count });
        if (db.Execute("update WorldShopCard set Count += @count where PlayerId = @player and ShopId = @shop and Name = @name", new { player, shop, name, count }, one) == 0
            && db.Execute("insert WorldShopCard (PlayerId, ShopId, Name, Count) select @player, @shop, @name, @count where exists (select 1 from WorldShop where PlayerId = @player and ShopId = @shop)", new { player, shop, name, count }, one) == 0)
            throw new RefusedException("There is no one here to sell to.");
        db.Execute("update WorldPlayer set Coins += @coins where PlayerId = @player", new { player, coins = price * count }, one);
        Note(db, one, player, "sold", shop, name, count, price * count);
        return true;
    });

    sealed record DeckRow(int DeckId, string Name, string Notes, DateTime Modified);
    sealed record DeckCardRow(int DeckId, int Section, string Name, int Count);

    public IReadOnlyList<WorldDeck> Decks(int player)
    {
        using var db = Open();
        var cards = db.Query<DeckCardRow>("select c.DeckId, convert(int, c.Section) Section, c.Name, c.Count from WorldDeckCard c join WorldDeck d on d.DeckId = c.DeckId where d.PlayerId = @player order by c.DeckId, c.Section, c.Position", new { player }).ToLookup(x => (x.DeckId, x.Section));
        IReadOnlyList<DeckEntry> Of(int deck, int section) => [.. cards[(deck, section)].Select(x => new DeckEntry(x.Name, x.Count))];
        return db.Query<DeckRow>("select DeckId, Name, Notes, Modified from WorldDeck where PlayerId = @player order by Modified desc", new { player })
            .Select(x => new WorldDeck(x.DeckId, x.Name, x.Notes, DateTime.SpecifyKind(x.Modified, DateTimeKind.Utc), Of(x.DeckId, 0), Of(x.DeckId, 1))).ToList();
    }

    /// <summary>Saves a deck: a new one, or over the one with this id. Returns its id.</summary>
    public int Save(int player, int? id, string name, string notes, IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        try
        {
            return Together((db, one) => Write(db, one, player, id, name, notes, main, side));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new RefusedException($"There\u2019s already a deck called {name}.");
        }
    }

    static int Write(SqlConnection db, SqlTransaction one, int player, int? id, string name, string notes, IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        if (id is null)
            id = db.ExecuteScalar<int>("insert WorldDeck (PlayerId, Name, Notes, Modified) output inserted.DeckId values (@player, @name, @notes, sysutcdatetime())", new { player, name, notes }, one);
        else if (db.Execute("update WorldDeck set Name = @name, Notes = @notes, Modified = sysutcdatetime() where DeckId = @id and PlayerId = @player", new { player, id, name, notes }, one) == 0)
            throw new RefusedException("That deck is gone.");
        db.Execute("delete WorldDeckCard where DeckId = @id", new { id }, one);
        foreach (var (entries, section) in new[] { (main, 0), (side, 1) })
            db.Execute("insert WorldDeckCard (DeckId, Section, Position, Name, Count) values (@id, @section, @at, @Name, @Count)",
                entries.Where(x => x.Count > 0).GroupBy(x => x.Name).Select((x, at) => new { id, section, at, Name = x.Key, Count = x.Sum(e => e.Count) }), one);
        return id.Value;
    }

    public bool Discard(int player, int id) => Together((db, one) =>
    {
        db.Execute("update WorldPlayer set DeckId = null where PlayerId = @player and DeckId = @id", new { player, id }, one);
        return db.Execute("delete WorldDeck where DeckId = @id and PlayerId = @player", new { player, id }, one) > 0;
    });

    /// <summary>Takes up a deck to play with.</summary>
    public bool Carry(int player, int id)
    {
        using var db = Open();
        return db.Execute("update WorldPlayer set DeckId = @id where PlayerId = @player and exists (select 1 from WorldDeck where DeckId = @id and PlayerId = @player)", new { player, id }) > 0;
    }
}
