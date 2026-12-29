namespace MTGWorld.Server;

/// <summary>
/// A saved game as the menu lists it. <see cref="Name"/> is null in one that was never given any, <see cref="Place"/> where the player last
/// was, <see cref="Sets"/> how many sets are out, and <see cref="Seconds"/> how long it has been played.
/// </summary>
public sealed record SavedGame(int Id, string Name, int Color, int Seed, int Coins, int Cards, int Worth, int Sets, string Place, int Seconds, DateTime Played);

/// <summary>What is known of a game beside what is in it. Whatever is null is left as it was; <see cref="More"/> is how many seconds it has been played since it last said so.</summary>
public sealed record SaveNote(string Name = null, string Place = null, int More = 0);

/// <summary>What saved games are called, where in the world they were left and how long they have been played: for the list on the menu.</summary>
public sealed class SavesModule(WorldStore store, WorldGame game) : IWorldModule
{
    /// <summary>How long a name may be, and how many seconds may be added at once.</summary>
    public const int Longest = 40, Most = 600;

    public string Key => "save";

    public string Tables => """
        if object_id('WorldSave') is null create table WorldSave (
            PlayerId int not null constraint PK_WorldSave primary key constraint FK_WorldSave_Player references WorldPlayer on delete cascade,
            Name nvarchar(40) null, Place nvarchar(100) null, Seconds int not null);
        """;

    sealed record Row(int PlayerId, string Name, string Place, int? Seconds, string Released, double? Walked);

    public void Map(RouteGroupBuilder world)
    {
        world.MapGet("/games", (HttpContext http) => Games(Visitor.Of(http)));
        world.MapPost("/players/{id:int}/save", (int id, SaveNote body) => { Keep(id, body); return Results.NoContent(); });
    }

    public object View(int player) => new { name = store.Together(w => w.Scalar<string>("select Name from WorldSave where PlayerId = @player", new { player })) };

    /// <summary>Every saved game of a visitor's, the one played last first. Looking at them changes nothing in them, not even in one from before its cards were things of their own.</summary>
    public IReadOnlyList<SavedGame> Games(Visitor who)
    {
        // How long a game had been played before anyone kept count is as long as the sun has been going round in it.
        var rows = store.Together(w => w.Query<Row>($"""
            select p.PlayerId, s.Name, s.Place, s.Seconds, r.Json Released, try_convert(float, json_value(t.Json, '$.time')) Walked from WorldPlayer p
            left join WorldSave s on s.PlayerId = p.PlayerId left join WorldState r on r.PlayerId = p.PlayerId and r.[Key] = '{WorldStore.ReleasedKey}'
            left join WorldState t on t.PlayerId = p.PlayerId and t.[Key] = 'world'
            """)).ToDictionary(x => x.PlayerId);
        return [.. game.Players(who).Where(x => x is not null && rows.ContainsKey(x.Id)).Select(x => (x, Row: rows[x.Id])).Select(g => new SavedGame(
            g.x.Id, g.Row.Name, g.x.Color, g.x.Seed, g.x.Coins, g.x.Cards, g.x.Worth, (int.TryParse(g.Row.Released, out var latest) ? latest : Before) + 1,
            g.Row.Place, g.Row.Seconds ?? (int)(g.Row.Walked ?? 0), g.x.Played))];
    }

    /// <summary>The latest set in a game that says nothing of it, as it is from before they came out one by one: Ice Age.</summary>
    const int Before = 6;

    public void Keep(int player, SaveNote note)
    {
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
        var (name, place) = (Cut(note.Name, Longest), Cut(note.Place, 100));
        if (note.Name is not null && name is null)
            throw new RefusedException("A name needs a letter or two.");
        store.Together(w =>
        {
            var of = new { player, name, place, more = Math.Clamp(note.More, 0, Most) };
            if (w.Execute("update WorldSave set Name = isnull(@name, Name), Place = isnull(@place, Place), Seconds += @more where PlayerId = @player", of) == 0)
                w.Execute("""
                    insert WorldSave (PlayerId, Name, Place, Seconds)
                    values (@player, @name, @place, @more + isnull((select convert(int, try_convert(float, json_value(Json, '$.time'))) from WorldState where PlayerId = @player and [Key] = 'world'), 0))
                    """, of);
        });
    }

    static string Cut(string text, int most) => text?.Trim() is { Length: > 0 } some ? some[..Math.Min(some.Length, most)].Trim() : null;
}
