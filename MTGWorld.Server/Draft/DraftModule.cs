using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;

namespace MTGWorld.Server;

/// <summary>Packs and drafts as a part of the game's server: their tables, their addresses (Shapes.cs lists them) and what the client is told.</summary>
public sealed class DraftModule : IWorldModule, IDisposable
{
    readonly Drafts _drafts;
    readonly DraftStore _store;
    readonly Tables _tables;
    readonly Timer _tidy;

    public DraftModule(WorldStore world, Calendar calendar, Market market, CardPool pool, CardCatalog catalog, DeckCatalog decks, MatchRegistry matches)
    {
        var ratings = new Ratings(pool, catalog, decks, market);
        _store = new DraftStore(world);
        _tables = new Tables(matches);
        _drafts = new Drafts(_store, world, calendar, market, ratings, new QuickGames(decks, ratings), _tables);
        // The duels on the road are tidied every minute, and whatever is no duel is thrown out then: these are put by a little sooner.
        _tidy = new Timer(_ => Tidy(DateTime.UtcNow + TimeSpan.FromSeconds(90)), null, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
    }

    public string Key => "drafts";
    public string Tables => DraftStore.Tables;
    public bool Keeps(string match) => _store.PlayerOf(match) is not null;
    public int? Whose(string match) => _store.PlayerOf(match);
    public object View(int player) => _drafts.Part(player);
    public Drafts Drafts => _drafts;

    public void Map(RouteGroupBuilder api)
    {
        var player = api.MapGroup("/players/{id:int}");
        player.MapGet("/packs", (int id) => _drafts.Packs(id));
        player.MapPost("/packs/buy", (int id, BuyPack body) => _drafts.Buy(id, body));
        player.MapPost("/packs/{pack:int}/open", (int id, int pack) => _drafts.Open(id, pack));
        player.MapPost("/packs/loose", (int id, BuyPack body) => _drafts.Loose(id, body));
        player.MapGet("/draft/offers", (int id) => _drafts.Offers(id));
        player.MapGet("/draft", (int id) => _drafts.Current(id) is { } draft ? Results.Ok(draft) : Results.NoContent());
        player.MapPost("/draft", (int id, SignUp body) => _drafts.Begin(id, body));
        player.MapPost("/draft/pick", (int id, PickBody body) => _drafts.Take(id, body));
        player.MapGet("/draft/suggest", (int id, bool? main) => _drafts.Suggest(id, main == true));
        player.MapPost("/draft/aside", (int id, AsideBody body) => _drafts.LayAside(id, body));
        player.MapPost("/draft/deck", (int id, DraftDeck body) => _drafts.Submit(id, body));
        player.MapPost("/draft/match", (int id) => _drafts.Play(id));
        player.MapPost("/draft/match/leave", (int id) => _drafts.GetUp(id));
        player.MapPost("/draft/keep", (int id, KeepBody body) => _drafts.Keep(id, body));
        player.MapPost("/draft/leave", (int id) => { _drafts.Leave(id); return Results.NoContent(); });
    }

    public void Tidy(DateTime now)
    {
        try
        {
            _tables.Tidy(now, x => _store.PlayerOf(x) is not null);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"The draft hall isn't tidy: {ex.Message}");
        }
    }

    public void Dispose() => _tidy.Dispose();
}
