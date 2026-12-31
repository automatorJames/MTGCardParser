namespace MTGWorld.Server;

/// <summary>The shops' constructed tournaments, the rules they are played by, and the decks they sell ready made.</summary>
public sealed class CupModule(Formats formats, Precons precons) : IWorldModule
{
    public string Key => "cup";

    public void Map(RouteGroupBuilder world)
    {
        // The same for every player, and for good, so that the page asks once for each set that comes out.
        world.MapGet("/formats/{released:int}", (int released) => formats.View(released));
        world.MapGet("/formats/{released:int}/change", (int released) => formats.Change(released) is { } change ? Results.Ok(change) : Results.NoContent());
        var player = world.MapGroup("/players/{id:int}");
        player.MapGet("/precons", (int id, int town, int day, int grade) => precons.Shelf(id, town, day, grade));
        player.MapPost("/precons", (int id, PreconDeal body) => precons.Buy(id, body));
    }
}
