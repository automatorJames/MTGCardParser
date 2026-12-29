using System.Diagnostics;
using System.Text.Json.Serialization;
using Microsoft.Extensions.FileProviders;
using MTGDuel.Server;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;

// The duel server: plays matches between a human in the browser and a bot (or two of either), with the engine
// authoritative here and each seat sent only what it may see. Serves the client (wwwroot, built from MTGDuel.Client),
// the card art (the assets folder tools/sync_card_art.py fills) and the saved game logs. See DUEL-GUI.md.
// (The tools below think as long as a match does: not on the efficiency cores alone, where Windows puts a process without a window.)
if (args is ["rethink" or "unweighed" or "likeness" or "leftout", ..])
    ConsoleUtility.FullSpeed.Request();
// `audit`: read saved games for bugs and file reports (Audit/GameAuditor.cs), without starting the server.
if (args is ["audit", ..])
{
    Environment.ExitCode = await MTGDuel.Server.Audit.AuditCommand.Run(args[1..]);
    return;
}
if (args is ["rethink", ..])
{
    Environment.ExitCode = MTGDuel.Server.Audit.RethinkCommand.Run(args[1..]);
    return;
}
if (args is ["shorthand", ..])
{
    Environment.ExitCode = MTGDuel.Server.Audit.ShorthandCommand.Run(args[1..]);
    return;
}
if (args is ["unweighed", ..])
{
    Environment.ExitCode = MTGDuel.Server.Audit.UnweighedCommand.Run(args[1..]);
    return;
}
if (args is ["leftout", ..])
{
    Environment.ExitCode = MTGDuel.Server.Audit.LeftOutCommand.Run(args[1..]);
    return;
}
if (args is ["likeness", ..])
{
    Environment.ExitCode = MTGDuel.Server.Audit.LikenessCommand.Run(args[1..]);
    return;
}
var builder = WebApplication.CreateBuilder(args);
// As the MTGDuel Windows service (Service/README.md): started and stopped by Windows, logging to the event log. A no-op otherwise.
builder.Host.UseWindowsService(o => o.ServiceName = "MTGDuel");
// Stopping doesn't wait out the open connections (a page's live connection kept it up for the default 30 s, holding
// its files against a publish): matches are saved as they go and resume, so there's nothing to drain.
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(3));
var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
settings.ResolveAgainst(builder.Environment.ContentRootPath);

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(_ =>
{
    var watch = Stopwatch.StartNew();
    var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
    Console.WriteLine($"Rules: {catalog.CardCount} names from {settings.RulesPath}; {catalog.NetDecks.Count(x => x.Playable)} of {catalog.NetDecks.Count} net decks playable ({watch.Elapsed.TotalSeconds:F1}s)");
    return catalog;
});
builder.Services.AddSingleton(new CardCatalog(settings.AssetsRoot));
builder.Services.AddSingleton<CardPool>();
builder.Services.AddSingleton(new Printings(settings.AssetsRoot));
builder.Services.AddSingleton(x => DeckLibrary.FromDatabase(settings.LibraryConnectionString, x.GetRequiredService<CardPool>()));
// The deck groups' file sits beside the decks' folder, not in it: every JSON file there is a deck.
builder.Services.AddSingleton(_ => new DeckGroups(Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(settings.UserDecksFolder))) ?? ".", "deck-groups.json")));
builder.Services.AddSingleton(x => new UserDecks(settings.UserDecksFolder, x.GetRequiredService<CardPool>(), x.GetRequiredService<Printings>()) { Library = x.GetRequiredService<DeckLibrary>() });
// The card pool is a few megabytes of JSON; compressed it's a fraction of that.
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
builder.Services.AddSingleton(new EngineInfo(settings.EngineCommit ?? EngineInfo.GitCommit(builder.Environment.ContentRootPath)));
// (The registry is made before the server starts, and asks for the rules, which take 20 seconds or more, only with its first match.)
builder.Services.AddSingleton(x => new Lazy<DeckCatalog>(x.GetRequiredService<DeckCatalog>));
builder.Services.AddSingleton(x => new Lazy<UserDecks>(x.GetRequiredService<UserDecks>));
builder.Services.AddSingleton<MatchRegistry>();
// The debug assistant: the local Claude Code CLI, with the match's tools served at /mcp (see Assistant/DuelAssistant.cs).
builder.Services.AddSingleton(new MTGDuel.Server.Assistant.LocalAgent(new() { ClaudePath = settings.ClaudePath, Model = settings.AssistantModel, Effort = settings.AssistantEffort }));
builder.Services.AddSingleton<MTGDuel.Server.Assistant.AssistantRegistry>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<MTGDuel.Server.Playtest.PlaytestSessions>();
// The playtest dashboard (#/playtest): runs started and stopped from it, orchestrators' heartbeats, and the counts it shows.
builder.Services.AddSingleton<MTGDuel.Server.Playtest.PlaytestRuns>();
builder.Services.AddSingleton<MTGDuel.Server.Playtest.Orchestrators>();
builder.Services.AddSingleton<MTGDuel.Server.Playtest.PlaytestStats>();
builder.Services.AddSingleton<MTGDuel.Server.Playtest.AdapterCheck>();
// The playtest protocol (tools/playtest/PROTOCOL.md): a client with a role is shown its role's tools only, and each tool
// call's output is counted against the seat's session (what the agents read: GET /api/matches/{id}/playtest/{seat}).
builder.Services.AddMcpServer().WithHttpTransport().WithTools<MTGDuel.Server.Assistant.DuelAssistantTools>()
    .WithRequestFilters(filters =>
    {
        filters.AddListToolsFilter(next => async (context, cancel) =>
        {
            var result = await next(context, cancel);
            var http = context.Services?.GetService<IHttpContextAccessor>()?.HttpContext;
            if (MTGDuel.Server.Assistant.DuelAssistantTools.RoleOf(http) is { } role && MTGDuel.Server.Playtest.PlaytestProtocol.Tools.TryGetValue(role, out var shown))
                result.Tools = result.Tools.Where(x => shown.Contains(x.Name)).ToList();
            return result;
        });
        filters.AddCallToolFilter(next => async (context, cancel) =>
        {
            var result = await next(context, cancel);
            var http = context.Services?.GetService<IHttpContextAccessor>()?.HttpContext;
            var match = MTGDuel.Server.Assistant.DuelAssistantTools.Value(http, MTGDuel.Server.Assistant.DuelAssistantTools.MatchHeader, "match");
            if (!string.IsNullOrEmpty(match) && int.TryParse(MTGDuel.Server.Assistant.DuelAssistantTools.Value(http, MTGDuel.Server.Assistant.DuelAssistantTools.SeatHeader, "seat"), out var seat))
                context.Services.GetRequiredService<MTGDuel.Server.Playtest.PlaytestSessions>().For(match, seat).Count(MTGDuel.Server.Assistant.DuelAssistantTools.RoleOf(http), context.Params?.Name,
                    result.Content?.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Sum(x => x.Text?.Length ?? 0) ?? 0);
            return result;
        });
    });
builder.Services.AddSignalR(o => o.MaximumReceiveMessageSize = 1 << 20)
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
// The rules loaded, then the matches being played when the server last stopped (a publish, a restart) taken up where
// they were, once the server has started rather than before: as a Windows service it has 30 seconds to say it started,
// and the two together can take longer (a request meanwhile waits for the rules). As it stops, the matches' logs are
// written out, which is what a resume replays.
var registry = app.Services.GetRequiredService<MatchRegistry>();
registry.ExpectRestore();
app.Lifetime.ApplicationStarted.Register(() => Task.Run(() =>
{
    app.Services.GetRequiredService<DeckCatalog>();
    if (registry.Restore() is > 0 and var resumed)
        Console.WriteLine($"Resumed {resumed} match{(resumed == 1 ? "" : "es")} from {settings.MatchesFolder}");
    // A resumed playtest is played as before: by its external playtester, seeing what its seat may see, with the stops
    // it was set up with (its session's settings are kept in its folder: lean stops were lost on a resume).
    var assistantRegistry = app.Services.GetRequiredService<MTGDuel.Server.Assistant.AssistantRegistry>();
    var playtestSessions = app.Services.GetRequiredService<MTGDuel.Server.Playtest.PlaytestSessions>();
    foreach (var resumedMatch in registry.All)
        foreach (var seat in resumedMatch.PlaytestSeats)
        {
            if (resumedMatch.Human(seat) is { } human)
                human.Stops.Settings = MTGDuel.Server.Playtest.PlaytestSessions.StopsFor(human.Stops.Settings, playtestSessions.For(resumedMatch.Id, seat).Settings.Stops);
            assistantRegistry.For(resumedMatch.Id, seat).Playtest("external");
            playtestSessions.Watch(resumedMatch, seat);
        }
    // Playtest runs the restart orphaned: resumed or marked interrupted, their matches stopped (Playtest/PlaytestRuns.cs).
    var runs = app.Services.GetRequiredService<MTGDuel.Server.Playtest.PlaytestRuns>();
    runs.SelfUrl = SelfUrl(app);
    foreach (var line in runs.Recover())
        Console.WriteLine($"Playtest run {line}");
    // The saved decks' summaries, after the matches are back: building the card pool and checking every deck takes several
    // seconds, which the setup screen's first deck list would otherwise wait for.
    app.Services.GetRequiredService<UserDecks>().All(bots: false);
    // The deck library too (the playtest runner's first call), so it's ready before anyone asks.
    try
    {
        app.Services.GetRequiredService<DeckLibrary>().Find([], [], playable: true);
    }
    catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
    {
        Console.WriteLine($"The deck library couldn't be read: {ex.Message}");
    }
}));
app.Lifetime.ApplicationStopping.Register(registry.FlushAll);
// Matches left for good end, looked for every minute.
registry.Dropped += app.Services.GetRequiredService<MTGDuel.Server.Assistant.AssistantRegistry>().Forget;
using var sweep = new Timer(_ => registry.Sweep(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

app.UseResponseCompression();
// Open to the local network, but what runs agents as this computer's user is for this computer.
app.Use(async (http, next) =>
{
    if (HereOnly.Guards(http.Request.Method, http.Request.Path) && !HereOnly.IsHere(http))
    {
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        await http.Response.WriteAsync(HereOnly.Refusal);
        return;
    }
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
if (Directory.Exists(settings.AssetsRoot))
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(settings.AssetsRoot),
        RequestPath = "/assets",
        // Art doesn't change once downloaded.
        OnPrepareResponse = x => x.Context.Response.Headers.CacheControl = "public, max-age=604800",
    });

app.MapHub<DuelHub>("/hubs/duel");
app.MapMcp("/mcp");
// Whether the debug assistant can run here: null when it can, otherwise why not.
app.MapGet("/api/assistant", async (HttpContext http, MTGDuel.Server.Assistant.AssistantRegistry assistants) => new { unavailable = HereOnly.IsHere(http) ? await assistants.Unavailable() : HereOnly.Refusal });

app.MapGet("/api/decks", (DeckCatalog decks) => decks.NetDecks
    .Select(x => new { x.Id, x.Format, x.Archetype, x.Source, x.MainCount, x.Playable, Missing = x.Missing.Count })
    .ToList());
app.MapGet("/api/decks/{**id}", (string id, DeckCatalog decks) => decks.NetDecks.FirstOrDefault(x => x.Id == id) is { } deck ? Results.Ok(deck) : Results.NotFound());
app.MapPost("/api/decks/check", (DeckTextBody body, DeckCatalog decks) => decks.Parse(body.Text ?? "", "pasted/check"));
app.MapGet("/api/bots", () => BotFactory.Kinds);

// The deck builder: the pool of cards a deck may hold, the saved decks, and reading a pasted list.
app.MapGet("/api/pool", (CardPool pool) => pool.View());
// Without the bot playtests' decks unless ?bots=true.
app.MapGet("/api/mydecks", (UserDecks mine, bool? bots) => mine.All(bots ?? false));
app.MapGet("/api/mydecks/{id}", (string id, UserDecks mine) => mine.Get(id) is { } deck ? Results.Ok(new { deck, problems = mine.Problems(deck) }) : Results.NotFound());
app.MapPost("/api/mydecks", (UserDeckInput input, UserDecks mine) => SaveDeck(mine, null, input));
app.MapPut("/api/mydecks/{id}", (string id, UserDeckInput input, UserDecks mine, DeckGroups groups) => SaveDeck(mine, id, input, groups));
app.MapDelete("/api/mydecks/{id}", (string id, UserDecks mine) => mine.Delete(id) ? Results.NoContent() : Results.NotFound());
// Named groups of the saved decks, which the setup screen narrows its lists and its random draws to.
app.MapGet("/api/deckgroups", (DeckGroups groups) => groups.All());
app.MapPost("/api/deckgroups", (DeckGroupInput input, DeckGroups groups) => SaveGroup(groups, null, input));
app.MapPut("/api/deckgroups/{id}", (string id, DeckGroupInput input, DeckGroups groups) => SaveGroup(groups, id, input));
app.MapDelete("/api/deckgroups/{id}", (string id, DeckGroups groups) => groups.Delete(id) ? Results.NoContent() : Results.NotFound());
// The deck library (read only), filtered by tags: ?tag=precon&tag=year:1997 (all of them), ?any=commander&any=brawl (one
// of them), ?playable=true (only decks the engine can run every card of), ?reload=true (read the database again).
app.MapGet("/api/library", (HttpRequest request, DeckLibrary library) =>
{
    if (request.Query["reload"] == "true")
        library.Reload();
    return library.Find(request.Query["tag"].Where(x => x is not null).ToList()!, request.Query["any"].Where(x => x is not null).ToList()!, request.Query["playable"] == "true");
});
app.MapGet("/api/library/tags", (DeckLibrary library) => library.TagCounts());
app.MapGet("/api/library/{**id}", (string id, DeckLibrary library) => library.Get(id) is { } deck ? Results.Ok(deck) : Results.NotFound());
// The net decks saved as the player's own (once each): from then on there's one list of decks.
app.MapPost("/api/mydecks/import-net", (UserDecks mine, DeckCatalog decks) => new { added = mine.ImportNetDecks(decks) });
// A set's symbol (an SVG from Scryfall's icon host), kept with the other assets once fetched.
app.MapGet("/api/setsymbol/{code}", async (string code, HttpContext http) =>
{
    if (code.Length is 0 or > 10 || !code.All(char.IsAsciiLetterOrDigit))
        return Results.NotFound();
    code = code.ToLowerInvariant();
    var folder = Path.Combine(settings.AssetsRoot, "setsymbols");
    var path = Path.Combine(folder, code + ".svg");
    if (!File.Exists(path))
    {
        try
        {
            var svg = await SetSymbols.Client.GetStringAsync($"https://svgs.scryfall.io/sets/{code}.svg");
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(path, svg);
        }
        catch (HttpRequestException)
        {
            return Results.NotFound();
        }
    }
    http.Response.Headers.CacheControl = "public, max-age=604800";
    return Results.File(path, "image/svg+xml");
});
app.MapPost("/api/import", (DeckTextBody body, DeckCatalog decks, Printings printings) => decks.Read(body.Text ?? "", printing: printings.Find));
// Every printing of every card in the pool, compactly ("lea:161 leb:162 …"): the deck builder's art choices.
app.MapGet("/api/printings", (CardPool pool, Printings printings) => printings.Compact(pool.View().Cards.Select(x => x.Name)));
// A printing's image by its reference: the art crop or the whole card, of a face; the card's default art while the sync
// hasn't downloaded it.
app.MapGet("/api/art/{set}/{number}/{kind}", (string set, string number, string kind, int? face, Printings printings, HttpContext http) =>
{
    if (printings.FileFor($"{set.ToLowerInvariant()}:{number}", kind, face ?? 0) is not { } path)
        return Results.NotFound();
    http.Response.Headers.CacheControl = "public, max-age=86400";
    return Results.File(path, "image/jpeg");
});
app.MapGet("/api/reports", () => MTGDuel.Server.Logs.BugReports.List(settings.ReportsFolder));
app.MapGet("/api/reports/{name}", (string name) =>
    name.IndexOfAny(['/', '\\']) < 0 && name.EndsWith(".json") && File.Exists(Path.Combine(settings.ReportsFolder, name))
        ? Results.File(Path.Combine(settings.ReportsFolder, name), "application/json")
        : Results.NotFound());
// A player's edit of a report they filed (an addressed one opens again), and marking one addressed.
app.MapPut("/api/reports/{name}", (string name, MTGDuel.Server.Logs.BugReportEdit edit) =>
{
    try
    {
        return MTGDuel.Server.Logs.BugReports.Edit(settings.ReportsFolder, name, edit) is { } edited ? Results.Ok(edited) : Results.NotFound();
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(ex.Message);
    }
});
app.MapPost("/api/reports/{name}/status", (string name, MTGDuel.Server.ReportStatusBody body) =>
{
    try
    {
        return MTGDuel.Server.Logs.BugReports.SetStatus(settings.ReportsFolder, name, body.Status, body.Resolution) is { } set ? Results.Ok(set) : Results.NotFound();
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(ex.Message);
    }
});
app.MapGet("/api/cards", (string[] name, CardCatalog cards) => cards.Lookup(name));
app.MapGet("/api/matches", (MatchRegistry matches) =>
{
    matches.AwaitRestored();
    return matches.Statuses();
});
// The matches their players left with "Save and leave", to go on with or delete.
app.MapGet("/api/saved-matches", (MatchRegistry matches) => matches.Saved().Select(x => new
{
    id = x.Id, savedUtc = x.UpdatedUtc, game = x.Games.Count + 1, bestOf = x.Setup.BestOf, seat = x.Setup.Seats.ToList().FindIndex(s => s.Human),
    seats = x.Setup.Seats.Select(s => new { name = s.Name, deck = MTGDuel.Server.Play.MatchRecord.DeckName(s.DeckId) }).ToList(),
}).ToList());
app.MapPost("/api/saved-matches/{id}/continue", (string id, MatchRegistry matches) =>
{
    try
    {
        return matches.Continue(id) ? Results.NoContent() : Results.NotFound();
    }
    catch (Microsoft.AspNetCore.SignalR.HubException ex)
    {
        return Results.BadRequest(ex.Message);
    }
});
app.MapDelete("/api/saved-matches/{id}", (string id, MatchRegistry matches) => matches.DeleteSaved(id));
// A match started over HTTP (by a script, or by the larger game when a battle begins); clients then join its seats on the hub.
// A seat of a debug match played by an agent outside the server through the /mcp tools (mode "external"), or that
// stopped ("stop"): tools/playtest/playtest.py starts an agent for it. auto: "trivial" (the default) answers decisions with
// one possible answer for the agent, "off" asks it everything; fileInvariants: file the invariant checks' high-confidence
// findings as reports (otherwise they're kept for the auditor). stops: "full" (the default) stops where the duel screen's
// default stops do and after the playtester's own spells; "lean" passes for it on the opponent's turn unless the opponent
// puts something on the stack it can answer, and after its own spells (fewer decisions, so fewer model calls). stretch:
// turns per stretch of play (0, the default: the whole game), after which the tools tell the playtester to stop.
// player, playerModel, playerEffort, auditor, auditorModel, auditorEffort: the agents the runner plays and audits the seat
// with (their reports say so); run: the runner's run id.
app.MapPost("/api/matches/{id}/playtest/{seat:int}", (string id, int seat, string mode, string auto, bool? fileInvariants, string stops, int? stretch, MatchRegistry matches,
    MTGDuel.Server.Assistant.AssistantRegistry assistants, MTGDuel.Server.Playtest.PlaytestSessions sessions, HttpRequest request) =>
{
    MTGDuel.Server.Play.Match match;
    try
    {
        match = matches.Get(id);
        if (!match.Debug)
            return Results.BadRequest(new { error = "Only a debug match can be playtested." });
    }
    catch (Microsoft.AspNetCore.SignalR.HubException ex)
    {
        return Results.NotFound(new { error = ex.Message });
    }
    if (mode is not ("external" or "stop"))
        return Results.BadRequest(new { error = "The mode is external or stop." });
    // A playtester answers its own spells too (Psychatog pumped in response to its own Sickening Dreams): priority isn't
    // passed for it after it casts.
    if (stops is not (null or "full" or "lean"))
        return Results.BadRequest(new { error = "stops is full or lean." });
    if (mode == "external" && match.Human(seat) is { } human)
        human.Stops.Settings = MTGDuel.Server.Playtest.PlaytestSessions.StopsFor(human.Stops.Settings, stops ?? "full");
    if (auto is not (null or "trivial" or "off"))
        return Results.BadRequest(new { error = "auto is trivial or off." });
    assistants.For(id, seat).Playtest(mode);
    match.MarkPlaytested(seat, mode == "external");
    if (mode == "external")
    {
        var session = sessions.For(id, seat);
        if (auto is not null)
            session.Auto = auto == "off" ? MTGDuel.Server.Playtest.AutoAnswerMode.Off : MTGDuel.Server.Playtest.AutoAnswerMode.Trivial;
        if (fileInvariants is bool file)
            session.AutoFileInvariants = file;
        if (stretch is int turns)
            session.StretchTurns = Math.Max(0, turns);
        MTGDuel.Server.Playtest.PlaytestAgent Agent(string role) => request.Query[role].ToString() is { Length: > 0 } platform
            ? new(platform, request.Query[role + "Model"].ToString() is { Length: > 0 } m ? m : null, request.Query[role + "Effort"].ToString() is { Length: > 0 } e ? e : null)
            : null;
        session.Save(x => x with
        {
            Stops = stops ?? "full", Player = Agent("player") ?? x.Player, Auditor = Agent("auditor") ?? x.Auditor,
            Run = request.Query["run"].ToString() is { Length: > 0 } run ? run : x.Run,
        });
        sessions.Watch(match, seat);
    }
    return Results.NoContent();
});
// A playtested seat's session: its settings, what was answered for it, its notes, the invariant findings and the tools'
// use (calls and characters returned, by role and tool).
app.MapGet("/api/matches/{id}/playtest/{seat:int}", (string id, int seat, MatchRegistry matches, MTGDuel.Server.Playtest.PlaytestSessions sessions) =>
{
    if (sessions.Existing(id, seat) is not { } session)
        return Results.NotFound(new { error = "No playtest session for that seat." });
    MTGDuel.Server.Play.Match match = null;
    try
    {
        match = matches.Get(id);
    }
    catch (Microsoft.AspNetCore.SignalR.HubException)
    {
    }
    return Results.Ok(new
    {
        protocol = MTGDuel.Server.Playtest.PlaytestProtocol.Version,
        auto = session.Auto.ToString().ToLowerInvariant(),
        session.AutoFileInvariants,
        session.StretchTurns,
        session.Settings.Stops,
        session.Settings.Player,
        session.Settings.Auditor,
        session.Settings.Run,
        session.AutoAnswered,
        session.DecisionsShown,
        notes = session.Notes,
        invariants = match?.Invariants?.Findings ?? [],
        logs = match?.Status().Games.Select(x => Path.GetFileName(x.LogPath)).ToList(),
        currentLog = match?.FlushedLog() is { } log ? Path.GetFileName(log) : null,
        seed = match?.Seed,
        tools = session.Stats.ToDictionary(x => x.Key, x => new { x.Value.Calls, x.Value.Chars }),
    });
});
app.MapPost("/api/matches", (MTGDuel.Server.Play.MatchSetup setup, MatchRegistry matches) =>
{
    try
    {
        return Results.Ok(new { id = matches.Create(setup).Id });
    }
    catch (Microsoft.AspNetCore.SignalR.HubException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});
app.MapGet("/api/logs", () => Directory.Exists(settings.LogsFolder)
    ? Directory.EnumerateFiles(settings.LogsFolder, "*.jsonl").Select(x => new FileInfo(x)).OrderByDescending(x => x.LastWriteTimeUtc)
        .Select(x => new { x.Name, x.Length, Modified = x.LastWriteTimeUtc }).ToList()
    : []);
app.MapGet("/api/logs/{name}", (string name) =>
    name.IndexOfAny(['/', '\\']) < 0 && name.EndsWith(".jsonl") && File.Exists(Path.Combine(settings.LogsFolder, name))
        ? Results.File(Path.Combine(settings.LogsFolder, name), "application/x-ndjson")
        : Results.NotFound());
app.MapGet("/api/replays/{name}", (string name, int? seat, bool? reveal, DeckCatalog decks) =>
{
    // A saved game, or a bug report's copy of its game's log up to the report.
    var path = Path.Combine(settings.LogsFolder, name);
    if (!File.Exists(path) && name.EndsWith(".log.jsonl"))
        path = Path.Combine(settings.ReportsFolder, name);
    if (name.IndexOfAny(['/', '\\']) >= 0 || !name.EndsWith(".jsonl") || !File.Exists(path))
        return Results.NotFound();
    try
    {
        return Results.Ok(MTGDuel.Server.Logs.ReplayFrames.Build(path, decks, seat ?? 0, reveal ?? false));
    }
    catch (Exception ex) when (ex is InvalidDataException or MTGDuel.Server.Logs.GameReplay.Diverged)
    {
        return Results.Problem(ex.Message, statusCode: 422);
    }
});
app.MapGet("/api/info", (CardCatalog cards, EngineInfo engine) => new { engine.Commit, settings.RulesPath, settings.AssetsRoot, settings.LogsFolder, settings.UserDecksFolder, settings.ReportsFolder, Cards = cards.Count });
// What this run of the server is: an open page polls it and reloads itself when the server comes back as another
// (a publish, or a restart in Visual Studio), so it never runs an old client against a new server.
var build = $"{app.Services.GetRequiredService<EngineInfo>().Commit}@{DateTime.UtcNow:O}";
app.MapGet("/api/build", (HttpContext http) =>
{
    http.Response.Headers.CacheControl = "no-store";
    return new { build };
});
MTGDuel.Server.Playtest.Dashboard.Map(app);
app.MapFallbackToFile("index.html");

app.Run();

// The address this server listens on, as a runner it starts should call it.
static string SelfUrl(WebApplication app)
{
    var addresses = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features
        .Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses ?? [];
    var url = addresses.FirstOrDefault(x => x.StartsWith("http://", StringComparison.Ordinal)) ?? addresses.FirstOrDefault();
    return url?.Replace("://[::]", "://localhost").Replace("://+", "://localhost").Replace("://*", "://localhost").Replace("://0.0.0.0", "://localhost").TrimEnd('/');
}

static IResult SaveGroup(DeckGroups groups, string id, DeckGroupInput input)
{
    try
    {
        return groups.Save(id, input) is { } group ? Results.Ok(group) : Results.NotFound(new { error = "That group is gone." });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
}

static IResult SaveDeck(UserDecks mine, string id, UserDeckInput input, DeckGroups groups = null)
{
    try
    {
        var deck = mine.Save(id, input);
        if (id is not null && deck.Id != id)
            groups?.Renamed(id, deck.Id);
        return Results.Ok(new { deck, problems = mine.Problems(deck) });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
}

namespace MTGDuel.Server
{
    public sealed record DeckTextBody(string Text);

    /// <summary>A report marked addressed (with what was done) or open again.</summary>
    public sealed record ReportStatusBody(string Status, string Resolution);

    /// <summary>The client set symbols are fetched with (a plain client name, nothing about the player).</summary>
    static class SetSymbols
    {
        public static readonly HttpClient Client = Make();

        static HttpClient Make()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MTGDuel/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("image/svg+xml,*/*");
            return client;
        }
    }

    /// <summary>The engine build the server plays with, recorded in every game log.</summary>
    public sealed record EngineInfo(string Commit)
    {
        public static string GitCommit(string folder)
        {
            try
            {
                using var git = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD") { WorkingDirectory = folder, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
                var commit = git?.StandardOutput.ReadToEnd().Trim();
                git?.WaitForExit();
                var dirty = Process.Start(new ProcessStartInfo("git", "status --porcelain --untracked-files=no") { WorkingDirectory = folder, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
                var changes = dirty?.StandardOutput.ReadToEnd().Trim();
                dirty?.WaitForExit();
                return string.IsNullOrEmpty(commit) ? "unknown" : string.IsNullOrEmpty(changes) ? commit : commit + "+dirty";
            }
            catch (Exception)
            {
                return "unknown";
            }
        }
    }
}
