namespace MTGWorld.Server;

/// <summary>A town the player has stood up for, and how it came about (defended, or whatever a bounty calls it).</summary>
public sealed record LinkView(int Town, string Name, string How, DateTime Since);

/// <summary>The latest who threatened a town, by the key the client gave them; done once they are beaten.</summary>
public sealed record ThreatView(string Key, int Town, string Foe, bool Done);

/// <summary>The part of the player's view called links.</summary>
public sealed record LinksView(IReadOnlyList<LinkView> Towns, ThreatView Threat);

/// <summary>Someone has come to a town's gate: under what key, which town by its number on the map and its name, what they call themselves, and whose deck they play.</summary>
public sealed record Threatening(string Key, int Town, string Name, string Foe, string Rival);

/// <summary>
/// The towns that count the player as a friend, each of which gives them a life on the road (<see cref="Balance.MostLinks"/> at most).
/// When a town is in trouble, and for how long, is the client's to say, as it has the clock and the map; whether the player
/// has beaten who threatens it is seen here, by the duel.
/// </summary>
public sealed class Links(WorldStore store, WorldGame game) : IWorldModule
{
    public string Key => "links";

    public string Tables => """
        if object_id('WorldLink') is null create table WorldLink (
            PlayerId int not null constraint FK_WorldLink_Player references WorldPlayer on delete cascade, Town int not null, Name nvarchar(60) not null,
            How varchar(16) not null, Since datetime2 not null, constraint PK_WorldLink primary key (PlayerId, Town));
        if object_id('WorldThreat') is null create table WorldThreat (
            PlayerId int not null constraint PK_WorldThreat primary key constraint FK_WorldThreat_Player references WorldPlayer on delete cascade,
            [Key] varchar(40) not null, Town int not null, Name nvarchar(60) not null, Foe nvarchar(100) not null, Rival nvarchar(256) not null, Done bit not null);
        """;

    public void Map(RouteGroupBuilder world)
    {
        world.MapPut("/players/{id:int}/links/threat", (int id, Threatening body) => Threaten(id, body));
        world.MapDelete("/players/{id:int}/links/threat", (int id) => Late(id));
    }

    public object View(int player) => store.Together(w => new LinksView(
        w.Query<LinkView>("select Town, Name, How, Since from WorldLink where PlayerId = @player order by Since, Town", new { player }),
        w.Single<ThreatView>("select [Key], Town, Foe, Done from WorldThreat where PlayerId = @player", new { player })));

    /// <summary>With how many towns the player has a link.</summary>
    public static int Count(WorldStore store, int player) => store.Together(w => w.Scalar<int>("select count(*) from WorldLink where PlayerId = @player", new { player }));

    /// <summary>
    /// Makes a link with a town, within whatever work it is the reward of; the client hears of it by the view. Says whether there was none before.
    /// </summary>
    /// <param name="town">The number of its site on the map.</param>
    /// <param name="how">In one word, as "bounty".</param>
    public static bool Make(Work w, int player, int town, string name, string how)
    {
        if (w.Execute("""
            insert WorldLink (PlayerId, Town, Name, How, Since) select @player, @town, @name, @how, sysutcdatetime()
            where not exists (select * from WorldLink with (updlock, holdlock) where PlayerId = @player and Town = @town)
            """, new { player, town, name = Short(name), how }) == 0)
            return false;
        w.Deed(player, "link", Short(name), 1, new { town, how });
        return true;
    }

    static string Short(string name) => name is not { Length: > 0 } ? throw new RefusedException("There is no such town.") : name[..Math.Min(name.Length, 60)];

    /// <summary>Someone is at a town's gate. Said twice, it is the same someone, beaten or not.</summary>
    public PlayerView Threaten(int player, Threatening by)
    {
        if (by.Key is not { Length: > 0 and <= 40 } || by.Foe is not { Length: > 0 and <= 60 } || Rivals.Of(by.Rival) is null)
            throw new RefusedException("Nobody of that name threatens anyone.");
        game.Now(player);
        store.Together(w =>
        {
            if (w.Scalar<string>("select [Key] from WorldThreat with (updlock, holdlock) where PlayerId = @player", new { player }) == by.Key)
                return;
            w.Execute("delete WorldThreat where PlayerId = @player", new { player });
            w.Execute("insert WorldThreat (PlayerId, [Key], Town, Name, Foe, Rival, Done) values (@player, @Key, @Town, @name, @foe, @Rival, 0)",
                new { player, by.Key, by.Town, name = Short(by.Name), foe = Duels.Called(by.Foe.Trim()), by.Rival });
        });
        return game.Now(player);
    }

    /// <summary>Nobody came in time: the link with the town, if there was one, is lost.</summary>
    public PlayerView Late(int player)
    {
        store.Together(w =>
        {
            if (w.Single<ThreatView>("select [Key], Town, Foe, Done from WorldThreat with (updlock) where PlayerId = @player", new { player }) is not { Done: false } threat)
                return;
            w.Execute("delete WorldThreat where PlayerId = @player", new { player });
            if (w.Single<string>("delete WorldLink output deleted.Name where PlayerId = @player and Town = @Town", new { player, threat.Town }) is { } name)
                w.Deed(player, "unlink", name, 1, new { town = threat.Town });
        });
        return game.Now(player);
    }

    /// <summary>Whoever threatens a town has been beaten: the town is a friend, if it wasn't.</summary>
    public void On(Deed deed)
    {
        if (deed.Kind != "duel" || deed.Get<bool?>("won") != true)
            return;
        store.Together(w =>
        {
            if (w.Single<Open>("select Town, Name, Foe from WorldThreat with (updlock) where PlayerId = @Player and Rival = @Subject and Done = 0", new { deed.Player, deed.Subject }) is not { } threat
                || !string.Equals(threat.Foe, deed.Get<string>("foe"), StringComparison.OrdinalIgnoreCase))
                return;
            w.Execute("update WorldThreat set Done = 1 where PlayerId = @Player", new { deed.Player });
            Make(w, deed.Player, threat.Town, threat.Name, "defended");
        });
    }

    sealed record Open(int Town, string Name, string Foe);
}
