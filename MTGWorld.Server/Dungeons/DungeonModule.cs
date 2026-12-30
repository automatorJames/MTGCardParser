using System.Text.Json;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>
/// The dungeons: what is at the end of each, and the life a player has left in the one they are in, which goes along with them from duel to
/// duel. A duel there is told by its place (<see cref="Challenge.Place"/>), dungeon/12/3 for the fourth in the way and dungeon/12/boss for the last.
/// </summary>
public sealed class DungeonModule : IWorldModule
{
    readonly WorldStore _store;
    readonly WorldGame _game;
    readonly Market _market;
    readonly Calendar _calendar;
    readonly MatchRegistry _matches;

    public DungeonModule(WorldStore store, WorldGame game, Market market, Calendar calendar, MatchRegistry matches)
    {
        (_store, _game, _market, _calendar, _matches) = (store, game, market, calendar, matches);
        _matches.Ended += x => Over(_matches, x);
    }

    public string Key => "dungeon";

    public string Tables => """
        if object_id('WorldDungeon') is null create table WorldDungeon (
            PlayerId int not null constraint FK_WorldDungeon_Player references WorldPlayer on delete cascade, [Key] varchar(40) not null, Kind varchar(20) not null, Depth int not null, Land int not null,
            Prize nvarchar(400) not null, Beaten datetime2 null, Taken datetime2 null, constraint PK_WorldDungeon primary key (PlayerId, [Key]));
        if object_id('WorldDungeonRun') is null create table WorldDungeonRun (
            PlayerId int not null constraint PK_WorldDungeonRun primary key constraint FK_WorldDungeonRun_Player references WorldPlayer on delete cascade, [Key] varchar(40) not null,
            Life int not null, Most int not null, Drunk bit not null, Dueling bit not null);
        if col_length('WorldDungeonRun', 'Flasks') is null alter table WorldDungeonRun add Flasks int not null constraint DF_WorldDungeonRun_Flasks default 0;
        """;

    public void Map(RouteGroupBuilder world)
    {
        world.MapPost("/players/{id:int}/dungeon/look", (int id, DungeonDoor body) => Look(id, body));
        world.MapPost("/players/{id:int}/dungeon/enter", (int id, DungeonDoor body) => Enter(id, body));
        world.MapPost("/players/{id:int}/dungeon/drink", (int id) => Drink(id));
        world.MapPost("/players/{id:int}/dungeon/flask", (int id) => Flask(id));
        world.MapPost("/players/{id:int}/dungeon/open", (int id, DungeonBoxed body) => Open(id, body));
        world.MapPost("/players/{id:int}/dungeon/leave", (int id) => Leave(id));
    }

    sealed record Row(string Key, string Kind, int Depth, int Land, string Prize, DateTime? Beaten, DateTime? Taken)
    {
        public DungeonDoor Door => new(Key, Kind, Depth, Land);
        public DungeonPrize What => JsonSerializer.Deserialize<DungeonPrize>(Prize, WorldStore.Json);
        public string Boss => Bosses.Of(Kind, Door.Castle, Land).Name;
    }
    /// <summary>Flasks is how many of theirs they have drunk.</summary>
    sealed record RunRow(string Key, int Life, int Most, bool Drunk, bool Dueling, int Flasks);

    static Row Known(Work w, int player, string key) => w.Single<Row>("select [Key], Kind, Depth, Land, Prize, Beaten, Taken from WorldDungeon with (updlock, holdlock) where PlayerId = @player and [Key] = @key", new { player, key });
    static RunRow Running(Work w, int player) => w.Single<RunRow>("select [Key], Life, Most, Drunk, Dueling, Flasks from WorldDungeonRun with (updlock) where PlayerId = @player", new { player });

    /// <summary>What is there, which is settled the first time anyone looks.</summary>
    Row Settled(Work w, int player, DungeonDoor at)
    {
        Dungeons.Open(at, w.Released(player));
        if (Known(w, player, at.Key) is { } known)
            return known;
        var prize = JsonSerializer.Serialize(Dungeons.Prize(Random.Shared, at, w.Released(player), _market, _calendar), WorldStore.Json);
        w.Execute("insert WorldDungeon (PlayerId, [Key], Kind, Depth, Land, Prize) values (@player, @Key, @Kind, @Depth, @Land, @prize)", new { player, at.Key, at.Kind, at.Depth, at.Land, prize });
        return Known(w, player, at.Key);
    }

    static bool HasBeaten(Work w, int player, string place) =>
        w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'duel' and json_value(Detail, '$.won') = 'true' and json_value(Detail, '$.place') = @place", new { player, place }) > 0;

    string Named(string pack) => pack is null ? null : _calendar.Set(pack)?.Name;

    public DungeonView Look(int player, DungeonDoor at)
    {
        at = Dungeons.Checked(at);
        var (row, released) = _store.Together(w => (Settled(w, player, at), w.Released(player)));
        var with = Dungeons.Boss(row.Door, released);
        var worn = _store.Together(w => Gear.Worn(w, player));
        return new(row.Key, with.Foe, with.Own.DeckName, Gear.Dress(worn, new(0, 0, 0, []), Balance.Sides(with, 0).Theirs, true).Theirs, Most(row.Door, Gear.Sum(worn)), row.What, Named(row.What.Pack), row.Beaten is not null);
    }

    /// <summary>The life one goes down with, wearing that.</summary>
    static int Most(DungeonDoor at, Does does) => Dungeons.Life(at) + does.Life + does.Deep;

    /// <summary>The player has changed what they wear: if they are in a dungeon, they can have so much life there from now on, but what they had lost doesn't come back.</summary>
    internal static void Refit(Work w, int player)
    {
        if (Running(w, player) is { } run && Known(w, player, run.Key) is { } row)
            w.Execute("update WorldDungeonRun set Most = @most, Life = iif(Life > @most, @most, Life) where PlayerId = @player", new { player, most = Most(row.Door, Gear.On(w, player)) });
    }

    /// <summary>The player goes down: with all their life, whatever was before.</summary>
    public PlayerView Enter(int player, DungeonDoor at)
    {
        at = Dungeons.Checked(at);
        _store.Together(w =>
        {
            var row = Settled(w, player, at);
            return w.Execute("delete WorldDungeonRun where PlayerId = @player; insert WorldDungeonRun (PlayerId, [Key], Life, Most, Drunk, Dueling) values (@player, @Key, @life, @life, 0, 0)", new { player, at.Key, life = Most(row.Door, Gear.On(w, player)) });
        });
        return _game.Now(player);
    }

    /// <summary>The fountain, once each time one goes down.</summary>
    public PlayerView Drink(int player)
    {
        if (_store.Together(w => Running(w, player)) is { } run && run.Life >= run.Most)
            throw new RefusedException("You have all your life already. Save the fountain for when you\u2019ve lost some.");
        if (_store.Together(w => w.Execute("update WorldDungeonRun set Drunk = 1, Life = iif(Life + @more > Most, Most, Life + @more) where PlayerId = @player and Drunk = 0", new { player, more = Dungeons.Draught })) == 0)
            throw new RefusedException("You have drunk from this fountain already.");
        return _game.Now(player);
    }

    /// <summary>A sip of what the player carries, which does as much as the fountain: so often each time one goes down.</summary>
    public PlayerView Flask(int player)
    {
        _store.Together(w =>
        {
            if (Running(w, player) is not { } run || run.Flasks >= Gear.On(w, player).Flask)
                throw new RefusedException("You have nothing left to drink.");
            if (run.Life >= run.Most)
                throw new RefusedException("You have all your life already. Save it for when you\u2019ve lost some.");
            return w.Execute("update WorldDungeonRun set Flasks += 1, Life = iif(Life + @more > Most, Most, Life + @more) where PlayerId = @player", new { player, more = Dungeons.Draught });
        });
        return _game.Now(player);
    }

    public PlayerView Leave(int player)
    {
        _store.Together(w => w.Execute("delete WorldDungeonRun where PlayerId = @player", new { player }));
        return _game.Now(player);
    }

    /// <summary>Opens a chest in the dungeon the player is in. The great one, which is 3, is only to be had once whoever stands before it is beaten, and a turnkey's once they are.</summary>
    public DungeonBox Open(int player, DungeonBoxed what)
    {
        if (what.Box is < 0 or >= Dungeons.FirstKeyed + Dungeons.Turnkeys)
            throw new RefusedException("There is no such chest.");
        var (row, run) = _store.Together(w => (Known(w, player, what.Key ?? ""), Running(w, player)));
        if (row is null || run?.Key != row.Key)
            throw new RefusedException("You aren\u2019t in there.");
        if (what.Box >= Dungeons.FirstKeyed && !_store.Together(w => HasBeaten(w, player, Dungeons.Turnkey(row.Key, what.Box - Dungeons.FirstKeyed))))
            throw new RefusedException("This chest is locked. Win the duel against whoever has the key first.");
        if (what.Box != 3)
        {
            var found = _game.Find(player, new Found(Dungeons.Rarity(what.Box, row.Depth), $"{row.Key}/box/{what.Box}", row.Door.Castle ? "a castle\u2019s chest" : "a dungeon\u2019s chest"));
            return new(found.Card, null, 0, found.Coins, found.Player);
        }
        if (row.Beaten is null)
            throw new RefusedException($"{row.Boss} is guarding this chest. Win the duel first.");
        var prize = _store.Together(w =>
        {
            if (w.Execute("update WorldDungeon set Taken = sysutcdatetime() where PlayerId = @player and [Key] = @Key and Beaten is not null and Taken is null", new { player, row.Key }) == 0)
                return null;
            var x = row.What;
            if (x.Card is not null)
                w.Gain(player, new NewCopy(x.Card, "found", row.Boss, Foil: Condition.IsFoil(Random.Shared)));
            if (x.Pack is not null)
                DraftStore.AddPacks(w, player, x.Pack, x.Packs, "dungeon");
            if (x.Coins > 0)
                w.Coins(player, x.Coins);
            w.Deed(player, "dungeon", row.Kind, 1, new { place = row.Key, depth = row.Depth, castle = row.Door.Castle, card = x.Card, pack = x.Pack, packs = x.Packs, coins = x.Coins });
            return x;
        });
        return new(prize?.Card, prize?.Pack, prize?.Packs ?? 0, prize?.Coins ?? 0, _game.Now(player), Named(prize?.Pack));
    }

    /// <summary>Whoever is met in the dungeon the player is in meets them with the life they have left; and the one at the end is who the server says it is.</summary>
    public Challenge Meet(int player, Challenge with)
    {
        if (with.Place is not { } place || !(place.StartsWith("dungeon/") || place.StartsWith("castle/")))
            return null;
        return _store.Together(w =>
        {
            if (Running(w, player) is not { } run || !place.StartsWith($"{run.Key}/"))
                return null;
            w.Execute("update WorldDungeonRun set Dueling = 1 where PlayerId = @player", new { player });
            var who = place == $"{run.Key}/boss" ? Dungeons.Boss(Known(w, player, run.Key).Door, w.Released(player))
                : Dungeons.IsTurnkey(run.Key, place) ? Dungeons.Keyed(Known(w, player, run.Key).Door, with)
                : with with { Kind = Balance.Road, More = 0, Ahead = null, House = null };
            return who with { Carried = run.Life };
        });
    }

    /// <summary>A match has ended: what life the player has left of it is what they go on with, and some more if it was a turnkey they beat.</summary>
    public void Over(MatchRegistry matches, MatchStatus status)
    {
        try
        {
            if (_store.Ante(status.Id) is { } ante && matches.Get(status.Id).Snapshot(0).View?.Players.FirstOrDefault(x => x.Seat == 0) is { } you)
                _store.Together(w =>
                {
                    var relief = status.Score[0] > status.Score[1] && Running(w, ante.PlayerId) is { } run && Dungeons.IsTurnkey(run.Key, w.Scalar<string>("select json_value(Detail, '$.place') from WorldAnte where AnteId = @AnteId", new { ante.AnteId })) ? Dungeons.Relief : 0;
                    if (status.Score[0] > status.Score[1])
                        relief += Gear.On(w, ante.PlayerId).Mend;
                    return w.Execute("update WorldDungeonRun set Life = iif(@life + @relief > Most, iif(@life > Most, @life, Most), @life + @relief), Dueling = 0 where PlayerId = @player and Dueling = 1", new { player = ante.PlayerId, life = Math.Max(1, you.Life), relief });
                });
        }
        catch (Exception ex)
        {
            // Then they go on with what they had before.
            Console.WriteLine($"What life was left in match {status.Id} isn't known: {ex.Message}");
        }
    }

    /// <summary>A duel was skipped (<see cref="Aids"/>): whoever was in one down there goes on with what life they had before it.</summary>
    public void Skipped(int player) => _store.Together(w => w.Execute("update WorldDungeonRun set Dueling = 0 where PlayerId = @player", new { player }));

    public void With(Work w, Deed deed)
    {
        if (deed.Kind != "duel" || deed.Get<string>("place") is not { } place || Running(w, deed.Player) is not { } run || !place.StartsWith($"{run.Key}/"))
            return;
        if (deed.Get<bool?>("won") != true)
            w.Execute("delete WorldDungeonRun where PlayerId = @Player", new { deed.Player });
        else if (place == $"{run.Key}/boss")
            w.Execute("update WorldDungeon set Beaten = isnull(Beaten, sysutcdatetime()) where PlayerId = @Player and [Key] = @Key", new { deed.Player, run.Key });
    }

    public object View(int player) => new DungeonPart(_store.Together(w => Running(w, player) is { } x ? new DungeonRunView(x.Key, x.Life, x.Most, x.Drunk, x.Dueling, Math.Max(0, Gear.On(w, player).Flask - x.Flasks)) : null));
}
