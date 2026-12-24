using MTGDuel.Server.Decks;
using MTGDuel.Server.Views;
using MTGEngine.Core;

namespace MTGDuel.Server.Logs;

/// <summary>A moment of a replayed game as one seat saw it (or, revealed, as it was): the view, the log so far, and what was being decided.</summary>
public sealed record ReplayFrame(SeatView View, IReadOnlyList<LogLine> Lines, PromptView Prompt, string Description);

/// <summary>
/// A saved game played again through the engine and cut into frames for the replay viewer: one at each decision
/// where something worth a log line had happened since the last frame, or where the viewing seat chose something itself.
/// </summary>
public static class ReplayFrames
{
    public static List<ReplayFrame> Build(string path, DeckCatalog catalog, int seat, bool reveal)
    {
        var replay = GameReplay.Read(path);
        var players = replay.Header.Players;
        var viewer = new PlayerId(players.FirstOrDefault(p => p.Seat == seat)?.Player ?? 0);
        var context = new ViewProjector.Context(replay.Header.MatchId, replay.Header.GameNumber, p => players.FirstOrDefault(x => x.Player == p.Value)?.Seat ?? p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        var frames = new List<ReplayFrame>();
        var lines = new List<LogLine>();
        var formatted = 0;
        Step? step = null;

        void Catch(Game game)
        {
            for (; formatted < game.Log.Count; formatted++)
            {
                if (game.Log[formatted] is StepBegan began)
                    step = began.Step;
                if (LogFormatter.Format(formatted, game.Log[formatted], game.State, viewer, reveal, formatted > 0 ? game.Log[formatted - 1] : null, step, game.Log) is { } line)
                    lines.Add(line);
            }
        }

        var game = replay.Run(catalog, (game, n, decision) =>
        {
            var recorded = replay.Answers[n];
            var own = decision.Player == viewer && !recorded.Auto;
            var before = lines.Count;
            Catch(game);
            // Something a player would notice happened (a log line), or the seat chose something itself.
            var grew = lines.Count > before;
            if (!grew && !own && frames.Count > 0)
                return;
            var prompt = Prompts.ToPrompt(n, game.State, decision);
            frames.Add(new ReplayFrame(ViewProjector.Project(game.State, viewer, context, reveal), lines.ToList(), prompt, Describe(game.State, decision, prompt, recorded)));
        });
        Catch(game);
        frames.Add(new ReplayFrame(ViewProjector.Project(game.State, viewer, context, reveal), lines.ToList(), null, game.State.Over ? "game over" : "end of log"));
        return frames;
    }

    static string Describe(GameState state, Decision decision, PromptView prompt, RecordedDecision recorded)
    {
        var who = state.Player(decision.Player).Name;
        var answer = recorded.Response;
        return prompt.Kind switch
        {
            "action" => $"{who}: {prompt.Actions?.ElementAtOrDefault(answer.Index)?.Text ?? "?"}{(recorded.Auto ? " (auto)" : "")}",
            "mulligan" => $"{who}: {(answer.Yes ? "keep" : "mulligan")}",
            "yesno" => $"{who}: {prompt.Text} {(answer.Yes ? "yes" : "no")}",
            "attackers" => $"{who} attacks with {answer.Objects?.Count ?? 0}",
            "blockers" => $"{who} blocks with {answer.Blocks?.Count ?? 0}",
            "choose" => $"{who} chose {prompt.Choices?.ElementAtOrDefault(answer.Index)}",
            "number" => $"{who} chose {answer.Number}",
            "divide" => $"{who}: {prompt.Text}: {(answer.Amounts is { } amounts ? string.Join(", ", amounts) : answer.Number.ToString())}",
            _ => $"{who}: {prompt.Text}",
        };
    }
}
