using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.FileProviders;
using System.Text.Json;
using System.Text.Json.Serialization;
using MTGDuel.Server;
using MTGDuel.Server.Assistant;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;

// The overworld game's server: who is playing, what cards and coins they have, their decks, and the shops. It keeps
// these in the Magic database (WorldStore) and knows the cards by the duel server's own code: the same pool, catalog
// and pictures. The duels are played here too, on that server's matches and its hub (Duels). The world itself, its map
// and its mobs, is the client's alone.
var builder = WebApplication.CreateBuilder(args);
// Published, it is a Windows service (Service/README.md); run any other way this does nothing.
builder.Host.UseWindowsService(o => o.ServiceName = "MTGWorld");
// The matches, logs and the rest go in folders of their own: a server takes up whatever it finds in its matches folder,
// and the duel server's are somebody's games.
// Only bug reports go where the duel server's do, as they are read together: each is a new file, marked as this game's.
// OVERWORLD_FOLDER sets a second copy of this server apart from the first.
var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGDuel", Environment.GetEnvironmentVariable("OVERWORLD_FOLDER") ?? "world");
var settings = new DuelSettings
{
    MatchesFolder = Path.Combine(folder, "matches"),
    LogsFolder = Path.Combine(folder, "games"),
    AssistantFolder = Path.Combine(folder, "assistant"),
    UserDecksFolder = Path.Combine(folder, "decks"),
};
builder.Configuration.GetSection("Duel").Bind(settings);
settings.ResolveAgainst(builder.Environment.ContentRootPath);

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(_ =>
{
    var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
    catalog.Add(Duels.Format, Duels.Decks);
    return catalog;
});
builder.Services.AddSingleton(new CardCatalog(settings.AssetsRoot));
builder.Services.AddWorld(settings.LibraryConnectionString);
builder.Services.AddSingleton(new EngineInfo(settings.EngineCommit ?? EngineInfo.GitCommit(builder.Environment.ContentRootPath)));
builder.Services.AddSingleton(x => new MatchRegistry(new(x.GetRequiredService<DeckCatalog>), settings, x.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<DuelHub>>(), x.GetRequiredService<EngineInfo>(), null));
// The hub asks after the assistant of a debug match. There are no debug matches here.
builder.Services.AddSingleton(new LocalAgent(new() { ClaudePath = settings.ClaudePath, Model = settings.AssistantModel, Effort = settings.AssistantEffort }));
builder.Services.AddSingleton<AssistantRegistry>();
builder.Services.AddOverworldAccess(builder.Configuration.GetSection("Access"));
builder.Services.AddSignalR(o => { o.MaximumReceiveMessageSize = 1 << 20; o.AddFilter<SeatGuard>(); }).AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(3));
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

var app = builder.Build();
app.Lifetime.ApplicationStopping.Register(() => app.Services.GetRequiredService<Duels>().Stop());
using var tidy = new Timer(_ => app.Services.GetRequiredService<Duels>().Tidy(DateTime.UtcNow), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
app.UseResponseCompression();
// Nothing is answered before it is known who asks.
app.UseMiddleware<Gate>();
// The game itself, as "npm run build" makes it, if it lies in wwwroot (Service/publish.ps1 puts it there; or --webroot says where):
// then this address is all there is to the game. Without it only the server is here, and vite has the page. What is in /app is named
// after its content and never changes; everything else is asked after each time.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = x => x.Context.Response.Headers.CacheControl = x.Context.Request.Path.StartsWithSegments("/app") ? "public, max-age=31536000, immutable" : "no-cache",
});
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

// What this run of the server is: an open page asks now and then, and loads itself again when another build answers.
var build = $"{app.Services.GetRequiredService<EngineInfo>().Commit}@{DateTime.UtcNow:O}";
app.MapGet("/api/build", (HttpContext http) =>
{
    http.Response.Headers.CacheControl = "no-store";
    return new { build };
});

app.MapAccounts();

var world = app.MapGroup("/api/world").OnlyTheirOwn(app.Services.GetRequiredService<WorldStore>());
world.MapGet("/values", (Market market) => market.Values.Select(x => new object[] { x.Name, x.Rarity, x.Price }));
world.MapGet("/players", (HttpContext http, WorldGame game) => game.Players(Visitor.Of(http)));
world.MapPost("/players", (NewGame body, HttpContext http, WorldGame game) => game.Begin(body.Color, body.Seed, Visitor.Of(http), body.Figure));
world.MapPost("/players/{id:int}/figure", (int id, Looks body, WorldGame game) => game.Dress(id, body.Figure));
world.MapGet("/players/{id:int}", (int id, WorldGame game, Duels duels) => game.Open(id) with { Duel = duels.Current(id) });
world.MapPost("/players/{id:int}/release", (int id, WorldGame game) => game.Release(id));
world.MapPost("/players/{id:int}/released", (int id, Turned body, WorldGame game) => game.Turn(id, body.Set));
world.MapGet("/players/{id:int}/state/{key}", (int id, string key, WorldStore store) => store.State(id, key) is { } json ? Results.Content(json, "application/json") : Results.NoContent());
world.MapPut("/players/{id:int}/state/{key}", (int id, string key, JsonElement body, string page, long? nth, WorldStore store) => { store.Keep(id, key, body, page, nth ?? 0); return Results.NoContent(); });
world.MapDelete("/players/{id:int}", (int id, bool? drafts, WorldStore store) => store.End(id, drafts != false) ? Results.NoContent() : Results.NotFound());
world.MapPost("/players/{id:int}/found", (int id, Found body, WorldGame game) => game.Find(id, body));
world.MapPost("/players/{id:int}/duels", (int id, Challenge body, WorldStore store, Duels duels) => duels.Begin(id, store.Met(id, body with { Key = null })));
world.MapPost("/players/{id:int}/duels/{duel:int}/leave", (int id, int duel, Duels duels) => duels.Leave(id, duel));
world.MapPost("/players/{id:int}/duels/{duel:int}/payoff", (int id, int duel, Duels duels) => duels.BuyOff(id, duel));
world.MapPost("/players/{id:int}/duels/{duel:int}/reroll", (int id, int duel, Roll body, Duels duels) => duels.Reroll(id, duel, body));
world.MapPost("/players/{id:int}/duels/{duel:int}/refit", (int id, int duel, Duels duels) => duels.Refit(id, duel));
world.MapPost("/players/{id:int}/coins", (int id, WorldGame game) => game.Grant(id));
world.MapGet("/players/{id:int}/shops/{shop:int}", (int id, int shop, int grade, WorldGame game) => game.Shop(id, shop, grade));
world.MapPost("/players/{id:int}/shops/{shop:int}/buy", (int id, int shop, Deal body, WorldGame game) => game.Buy(id, shop, body));
world.MapPost("/players/{id:int}/shops/{shop:int}/sell", (int id, int shop, Deal body, WorldGame game) => game.Sell(id, shop, body));
world.MapPost("/players/{id:int}/shops/{shop:int}/sleeves", (int id, int shop, Sleeving body, WorldGame game) => game.Sleeve(id, shop, body));
world.MapGet("/players/{id:int}/decks", (int id, WorldGame game) => game.Decks(id));
world.MapPost("/players/{id:int}/decks", (int id, DeckBody body, WorldGame game) => game.Save(id, null, body));
world.MapPut("/players/{id:int}/decks/{deck:int}", (int id, int deck, DeckBody body, WorldGame game) => game.Save(id, deck, body));
world.MapDelete("/players/{id:int}/decks/{deck:int}", (int id, int deck, WorldStore store) => store.Discard(id, deck) ? Results.NoContent() : Results.NotFound());
world.MapPost("/players/{id:int}/decks/{deck:int}/carry", (int id, int deck, WorldStore store) => store.Carry(id, deck) ? Results.NoContent() : Results.NotFound());
foreach (var module in app.Services.GetRequiredService<Modules>().All)
    module.Map(world);

app.MapHub<DuelHub>("/hubs/duel");

// Reading the rules takes some seconds: started at once, and not when the first page asks. The duels being played when
// the server last stopped are taken up where they were; whoever asks for one meanwhile waits for it.
var matches = app.Services.GetRequiredService<MatchRegistry>();
matches.ExpectRestore();
app.Lifetime.ApplicationStarted.Register(() => Task.Run(() =>
{
    var watch = Stopwatch.StartNew();
    if (app.Services.GetRequiredService<Duels>().Restore() is > 0 and var resumed)
        Console.WriteLine($"{resumed} duels taken up again");
    var market = app.Services.GetRequiredService<Market>();
    Console.WriteLine($"{market.Values.Count:N0} cards on the market ({watch.Elapsed.TotalSeconds:F1}s)");
}));
app.Run();

namespace MTGWorld.Server
{
    public sealed record NewGame(int Color, int Seed, int Figure = 0);
    /// <summary>What the player looks like: a man (0) or a woman (1).</summary>
    public sealed record Looks(int Figure);
    /// <summary>Which set is to be the latest that is out, by its place in the order.</summary>
    public sealed record Turned(int Set);
    public sealed record DeckBody(string Name, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, string Notes);

    /// <summary>
    /// A card bought or sold, for how much in all as the player was told: which ware of the shop's, or which of the player's copies, if it
    /// matters; and what the shop is called, for the copy to remember.
    /// </summary>
    public sealed record Deal(string Name, int Count, int Price, int? Ware = null, IReadOnlyList<int> Copies = null, string Where = null);

    /// <summary>Sleeves for the deck one carries, by their place in <see cref="Condition.Sleeves"/>.</summary>
    public sealed record Sleeving(int Kind);

    /// <summary>Something found: how rare it is, at which place, if it can only be found there once, and what to call where it was.</summary>
    public sealed record Found(int Rarity, string Place, string Where = null);
}
