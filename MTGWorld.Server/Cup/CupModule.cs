using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;

namespace MTGWorld.Server;

/// <summary>The shops' constructed tournaments, the rules they are played by, and the decks they sell ready made.</summary>
public sealed class CupModule : IWorldModule, IDisposable
{
    readonly Formats _formats;
    readonly Precons _precons;
    readonly CupStore _store;
    readonly Tables _tables;
    readonly Timer _tidy;
    public Cups Cups { get; }

    public CupModule(WorldStore world, Calendar calendar, Market market, Formats formats, CupDecks known, Precons precons, CardPool pool, CardCatalog catalog, DeckCatalog decks, MatchRegistry matches)
    {
        (_formats, _precons, _store, _tables) = (formats, precons, new CupStore(world), new Tables(matches));
        Cups = new Cups(_store, world, calendar, market, formats, known, new QuickGames(decks, new Ratings(pool, catalog, decks, market)), _tables);
        // As with the drafts: a little sooner than whatever is no duel is thrown out.
        _tidy = new Timer(_ => Tidy(DateTime.UtcNow + TimeSpan.FromSeconds(90)), null, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
    }

    public string Key => "cup";
    public string Tables => CupStore.Tables;
    public bool Keeps(string match) => _store.PlayerOf(match) is not null;
    public int? Whose(string match) => _store.PlayerOf(match);
    public object View(int player) => Cups.Part(player);

    public void Map(RouteGroupBuilder world)
    {
        // The same for every player, and for good, so that the page asks once for each set that comes out.
        world.MapGet("/formats/{released:int}", (int released) => _formats.View(released));
        world.MapGet("/formats/{released:int}/change", (int released, int? since) => _formats.Change(released, since) is { } change ? Results.Ok(change) : Results.NoContent());
        var player = world.MapGroup("/players/{id:int}");
        player.MapGet("/precons", (int id, int town, int day, int grade) => _precons.Shelf(id, town, day, grade));
        player.MapPost("/precons", (int id, PreconDeal body) => _precons.Buy(id, body));
        player.MapPost("/cup/offer", (int id, CupEntry body) => Cups.Offer(id, body));
        player.MapGet("/cup", (int id) => Cups.Current(id) is { } cup ? Results.Ok(cup) : Results.NoContent());
        player.MapPost("/cup", (int id, CupEntry body) => Cups.Begin(id, body));
        player.MapPost("/cup/match", (int id) => Cups.Play(id));
        player.MapPost("/cup/match/leave", (int id) => Cups.GetUp(id));
        player.MapPost("/cup/keepsake", (int id, CupChoice body) => Cups.Choose(id, body));
        player.MapPost("/cup/leave", (int id) => { Cups.Leave(id); return Results.NoContent(); });
    }

    public void Tidy(DateTime now)
    {
        try
        {
            _tables.Tidy(now, x => _store.PlayerOf(x) is not null);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"The tournament tables aren\u2019t tidy: {ex.Message}");
        }
    }

    public void Dispose() => _tidy.Dispose();
}
