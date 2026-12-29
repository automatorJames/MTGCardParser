using System.Text.Json;
using System.Text.Json.Nodes;
using MTGDuel.Server;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Logs;

namespace MTGWorld.Server;

/// <summary>Something wrong in the world around the duels, in the player's words: whose game it is, if one has been opened, and in <see cref="Client"/> where they stood and what the page knew.</summary>
public sealed record WorldReport(int? Player, string Title, string Description, string Category, JsonElement? Client);

/// <summary>
/// What helps whoever plays, or works on the game, past the game itself: bug reports from anywhere, and a duel that is skipped. What is offered at
/// the table (a step back, a bot to sit in, a duel ended as won or lost) is the match's own (<see cref="MTGDuel.Server.Play.MatchSetup.PartOf"/>).
/// </summary>
public sealed class Aids(WorldStore store, WorldGame game, MatchRegistry matches, DuelSettings settings, EngineInfo engine, DungeonModule dungeons) : IWorldModule
{
    /// <summary>By what a report says that it comes from this game.</summary>
    public const string Game = "overworld";

    public string Key => "aids";

    public void Map(RouteGroupBuilder world)
    {
        world.MapPost("/players/{id:int}/duels/{duel:int}/skip", (int id, int duel) => Skip(id, duel));
        world.MapPost("/report", (WorldReport body, HttpContext http) => Report(body, Visitor.Of(http)));
    }

    /// <summary>The duel never was: nothing is won, lost or written down, and the match is thrown away. One that is over already stays as it ended.</summary>
    public PlayerView Skip(int player, int duel)
    {
        var ante = store.Ante(player, duel) ?? throw new RefusedException("There is no such duel.");
        if (ante is { Won: null, MatchId: { } match } && matches.All.FirstOrDefault(x => x.Id == match)?.Status().Phase is not "over")
        {
            // First of all it is for nothing, so that the end of the match has nothing to settle.
            store.Void(duel);
            matches.Discard(match);
            dungeons.Skipped(player);
        }
        return game.Now(player);
    }

    /// <summary>Writes a report as a new file beside those from the duel screen, marked as this game's.</summary>
    public BugReportSaved Report(WorldReport body, Visitor who = null)
    {
        who ??= Visitor.Here;
        var kind = BugReportKinds.Parse(body.Category) ?? throw new RefusedException("Choose what kind of report this is.");
        if (string.IsNullOrWhiteSpace(body.Title) && string.IsNullOrWhiteSpace(body.Description))
            throw new RefusedException("Say in a few words what went wrong.");
        if (body.Player is { } theirs && !store.Owns(who, theirs))
            throw new RefusedException("There is no such game.");
        var now = body.Player is { } player ? game.Now(player) : null;
        return BugReports.Write(settings.ReportsFolder, new JsonObject
        {
            ["title"] = string.IsNullOrWhiteSpace(body.Title) ? "(untitled)" : body.Title.Trim(),
            ["description"] = SeatGuard.Signed(who, body.Description ?? ""),
            ["category"] = kind,
            ["game"] = Game,
            ["createdUtc"] = DateTime.UtcNow,
            ["reporter"] = new JsonObject { ["player"] = body.Player },
            ["engineCommit"] = engine.Commit,
            ["world"] = now is null ? null : new JsonObject
            {
                ["seed"] = now.Seed, ["color"] = now.Color, ["released"] = now.Released, ["coins"] = now.Coins, ["cards"] = now.Cards.Sum(x => x.Count),
                ["deck"] = now.Decks.FirstOrDefault(x => x.Id == now.DeckId)?.Name,
            },
            ["client"] = body.Client is { } client ? JsonNode.Parse(client.GetRawText()) : null,
        }, $"world{body.Player}", 0, 0, null);
    }
}
