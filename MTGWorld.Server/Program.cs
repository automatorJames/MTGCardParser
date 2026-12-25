using System.Diagnostics;
using Microsoft.Extensions.FileProviders;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGWorld.Server;

// The overworld game's server: who is playing, what cards and coins they have, their decks, and the shops. It keeps
// these in the Magic database (WorldStore) and knows the cards by the duel server's own code: the same pool, catalog
// and pictures. No duels are played here yet. The world itself, its map and its mobs, is the client's alone.
var builder = WebApplication.CreateBuilder(args);
var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
settings.ResolveAgainst(builder.Environment.ContentRootPath);

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(_ => new DeckCatalog(settings.RulesPath, settings.DecksFolder));
builder.Services.AddSingleton(new CardCatalog(settings.AssetsRoot));
builder.Services.AddSingleton<CardPool>();
builder.Services.AddSingleton(new WorldStore(settings.LibraryConnectionString));
// Only cards the engine can run are traded, or found.
builder.Services.AddSingleton(x =>
{
    var pool = x.GetRequiredService<CardPool>();
    return new Market(x.GetRequiredService<WorldStore>().Values().Where(v => pool.Card(v.Name) is not null));
});
builder.Services.AddSingleton<WorldGame>();
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

var app = builder.Build();
app.UseResponseCompression();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(settings.AssetsRoot),
    RequestPath = "/assets",
    OnPrepareResponse = x => x.Context.Response.Headers.CacheControl = "public, max-age=604800",
});
// What was refused is said in words the game shows the player.
app.Use(async (http, next) =>
{
    try
    {
        await next();
    }
    catch (RefusedException ex)
    {
        http.Response.StatusCode = StatusCodes.Status409Conflict;
        await http.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

// The cards, as the duel server gives them to its deck builder, which the game borrows.
app.MapGet("/api/pool", (CardPool pool) => pool.View());
app.MapGet("/api/cards", (string[] name, CardCatalog cards) => cards.Lookup(name));
app.MapPost("/api/import", (DeckTextBody body, DeckCatalog decks) => decks.Read(body.Text ?? ""));

var world = app.MapGroup("/api/world");
world.MapGet("/values", (Market market) => market.Values.Select(x => new object[] { x.Name, x.Rarity, x.Price }));
world.MapGet("/players", (WorldGame game) => game.Players());
world.MapPost("/players", (NewGame body, WorldGame game) => game.Begin(body.Color, body.Seed));
world.MapGet("/players/{id:int}", (int id, WorldGame game) => game.Open(id));
world.MapDelete("/players/{id:int}", (int id, WorldStore store) => store.End(id) ? Results.NoContent() : Results.NotFound());
world.MapPost("/players/{id:int}/found", (int id, Found body, WorldGame game) => game.Find(id, body));
world.MapPost("/players/{id:int}/ante", (int id, Challenge body, WorldGame game) => game.Stake(id, body.Rival));
world.MapPost("/players/{id:int}/coins", (int id, WorldGame game) => game.Grant(id));
world.MapGet("/players/{id:int}/shops/{shop:int}", (int id, int shop, int grade, WorldGame game) => game.Shop(id, shop, grade));
world.MapPost("/players/{id:int}/shops/{shop:int}/buy", (int id, int shop, Deal body, WorldGame game) => game.Buy(id, shop, body));
world.MapPost("/players/{id:int}/shops/{shop:int}/sell", (int id, int shop, Deal body, WorldGame game) => game.Sell(id, shop, body));
world.MapGet("/players/{id:int}/decks", (int id, WorldGame game) => game.Decks(id));
world.MapPost("/players/{id:int}/decks", (int id, DeckBody body, WorldGame game) => game.Save(id, null, body));
world.MapPut("/players/{id:int}/decks/{deck:int}", (int id, int deck, DeckBody body, WorldGame game) => game.Save(id, deck, body));
world.MapDelete("/players/{id:int}/decks/{deck:int}", (int id, int deck, WorldStore store) => store.Discard(id, deck) ? Results.NoContent() : Results.NotFound());
world.MapPost("/players/{id:int}/decks/{deck:int}/carry", (int id, int deck, WorldStore store) => store.Carry(id, deck) ? Results.NoContent() : Results.NotFound());

// Reading the rules takes some seconds: started at once, and not when the first page asks.
app.Lifetime.ApplicationStarted.Register(() => Task.Run(() =>
{
    var watch = Stopwatch.StartNew();
    var market = app.Services.GetRequiredService<Market>();
    Console.WriteLine($"{market.Values.Count:N0} cards on the market ({watch.Elapsed.TotalSeconds:F1}s)");
}));
app.Run();

namespace MTGWorld.Server
{
    public sealed record NewGame(int Color, int Seed);
    public sealed record DeckBody(string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes);

    /// <summary>A card bought or sold, for how much as the player was told, and at which grade of shop.</summary>
    public sealed record Deal(string Name, int Count, int Price);

    /// <summary>A duel about to begin, with whoever plays this mob's deck.</summary>
    public sealed record Challenge(string Rival);

    /// <summary>Something found: how rare it is, and where, if it can only be found there once.</summary>
    public sealed record Found(int Rarity, string Place);
}
