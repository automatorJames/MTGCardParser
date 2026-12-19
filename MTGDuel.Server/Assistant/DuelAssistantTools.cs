using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;

namespace MTGDuel.Server.Assistant;

/// <summary>
/// The debug assistant's view of its match, as MCP tools served at <c>/mcp</c>. Which match and seat come from the headers
/// the assistant's MCP config sends (<see cref="DuelAssistant"/> writes it), so the tools take no match id. Everything here
/// reads, except <see cref="FileReport"/>.
/// </summary>
[McpServerToolType]
public sealed class DuelAssistantTools(IHttpContextAccessor http, MatchRegistry matches, AssistantRegistry assistants, DeckCatalog decks, DuelSettings settings)
{
    public const string MatchHeader = "X-Duel-Match", SeatHeader = "X-Duel-Seat";

    static readonly JsonSerializerOptions Json = new(EventJson.Options) { WriteIndented = false };

    (Match Match, int Seat) Current()
    {
        var headers = http.HttpContext?.Request.Headers ?? throw new McpException("No request to read the match from.");
        var id = headers[MatchHeader].ToString();
        if (!int.TryParse(headers[SeatHeader].ToString(), out var seat))
            throw new McpException("The assistant's MCP config doesn't say which seat it serves.");
        try
        {
            var match = matches.Get(id);
            return match.Debug ? (match, seat) : throw new McpException("Not a debug match.");
        }
        catch (Microsoft.AspNetCore.SignalR.HubException ex)
        {
            throw new McpException(ex.Message + " (the match has ended or the server restarted).");
        }
    }

    /// <summary>
    /// The game as the tools show it: a playtester plays the seat fairly, from what its player may see (not the
    /// opponent's hand, a face-down creature's name, the library's order); otherwise, debugging, the whole game.
    /// </summary>
    // A playtester's seat: its assistant playtesting, or the match noting it so (resumed after a restart, before the assistant is back).
    bool Playtesting(Match match, int seat) => assistants.Existing(match.Id, seat) is { Playtesting: true } || match.Playtested(seat);

    MTGDuel.Server.Views.SeatView View(Match match, int seat) => Playtesting(match, seat) ? match.PlayerView(seat) : match.WholeView(seat);

    [McpServerTool(Name = "overview", ReadOnly = true), Description("The match: its seats (who's human, which bot, which deck), the score, the game and turn, each player's life and hand size, and what the player is being asked right now.")]
    public string Overview()
    {
        var (match, seat) = Current();
        var status = match.Status();
        var view = View(match, seat);
        var (_, prompt, _) = match.Snapshot(seat);
        var text = new StringBuilder();
        text.AppendLine($"Match {status.Id}: {status.Phase}, game {status.GameNumber} of best-of-{status.BestOf}, score {string.Join("-", status.Score)}.");
        foreach (var s in status.Seats)
            text.AppendLine($"Seat {s.Index}: {s.Name} ({(s.Human ? "human" : "bot " + s.Bot)}), deck {s.DeckId}{(s.Index == seat ? " - the player asking" : "")}");
        foreach (var g in status.Games)
            text.AppendLine($"Game {g.GameNumber}: {(g.WinnerSeat is int w ? $"seat {w} won" : "drawn")} ({g.Reason}) after {g.Turns} turns.");
        if (view is not null)
            text.AppendLine(JsonSerializer.Serialize(new { view.Turn, view.Step, view.ActivePlayer, view.PriorityPlayer, Players = view.Players }, Json));
        if (prompt is not null)
            text.AppendLine($"The player is being asked ({prompt.Kind}): {prompt.Text}");
        return text.ToString();
    }

    [McpServerTool(Name = "state", ReadOnly = true), Description("The game as it is now as JSON (while playtesting, what the player may see; otherwise the whole game, nothing hidden) from the asking player's side: players (life, counters), every zone's cards with their object ids, the battlefield with tapped/counters/damage/attachments, the stack with targets, combat.")]
    public string State()
    {
        var (match, seat) = Current();
        return View(match, seat) is { } view ? JsonSerializer.Serialize(view, Json) : "No game in progress.";
    }

    [McpServerTool(Name = "log", ReadOnly = true), Description("The game log as the player reads it: one line each, \"#index t<turn> <step> [kind] text\". The index is the engine event the line tells of (see `events`). By default the last 60 lines.")]
    public string Log(
        [Description("First event index to show (inclusive); omit for the most recent lines.")] int? from = null,
        [Description("How many lines at most.")] int count = 60,
        [Description("Only lines containing this text (any case).")] string search = null)
    {
        var (match, seat) = Current();
        var (_, _, lines) = match.Snapshot(seat);
        IEnumerable<Views.LogLine> shown = lines;
        if (!string.IsNullOrWhiteSpace(search))
            shown = shown.Where(x => x.Text.Contains(search, StringComparison.OrdinalIgnoreCase));
        shown = from is int start ? shown.Where(x => x.Index >= start).Take(count) : shown.TakeLast(count);
        var text = string.Join("\n", shown.Select(x => $"#{x.Index} t{x.Turn} {x.Step} [{x.Kind}] {x.Text}"));
        return text.Length == 0 ? "No lines." : text;
    }

    [McpServerTool(Name = "events", ReadOnly = true), Description("The engine's raw events, as JSON, from an index on: what a log line stands for, and what happened that the log doesn't word (triggers, state-based actions, zone changes with their new object ids).")]
    public string Events(
        [Description("First event index.")] int from,
        [Description("How many at most (up to 200).")] int count = 30)
    {
        var (match, seat) = Current();
        var (total, events) = match.Events(from, Math.Clamp(count, 1, 200));
        // A playtester doesn't learn the opponent's deck from the cards made at the start: a card it can't see now is unnamed.
        if (Playtesting(match, seat) && match.PlayerView(seat) is { } view)
        {
            var seen = view.Objects.Where(x => x.Name is not null).Select(x => x.Id).ToHashSet();
            foreach (var e in events)
                if (e?["object"] is JsonObject made && made["card"] is not null && made["id"]?.GetValue<int>() is { } id && !seen.Contains(id))
                    made["card"] = "a hidden card";
        }
        return $"{total} events in the game so far.\n" + string.Join("\n", events.Select(x => x?.ToJsonString(Json)));
    }

    [McpServerTool(Name = "bot_decisions", ReadOnly = true), Description("The bot's recent decisions, newest last: turn and step, what it was asked, what it chose, how long it took, and for a searching bot the plans it weighed (games played out with each, win chance), best first.")]
    public string BotDecisions(
        [Description("How many decisions at most.")] int count = 15,
        [Description("Only this turn's.")] int? turn = null,
        [Description("Only this kind of decision: action, targets, attackers, blockers, yesno, choose, number, mulligan, bottom.")] string kind = null,
        [Description("How many plans to show for each search.")] int plans = 6)
    {
        var (match, seat) = Current();
        var game = match.Status().GameNumber;
        // A playtester sees the bot's plans without the names of cards it can't see (the bot's hand).
        var hidden = Playtesting(match, seat) && match.PlayerView(seat) is { } view && match.WholeView(seat) is { } whole
            ? whole.Objects.Where(x => x.Name is not null && view.Objects.FirstOrDefault(v => v.Id == x.Id)?.Name is null).Select(x => x.Name)
                .Except(view.Objects.Where(x => x.Name is not null).Select(x => x.Name)).OrderByDescending(x => x.Length).ToList()
            : [];
        string Redact(string text) => hidden.Aggregate(text, (t, name) => t?.Replace(name, "a hidden card"));
        var shown = match.BotDecisions().Where(x => x.Game == game && (turn is null || x.Turn == turn) && (kind is null || x.Kind == kind)).TakeLast(Math.Max(1, count)).ToList();
        if (shown.Count == 0)
            return "No bot decisions recorded that match (only decisions made since the server started, in this game, are kept).";
        var text = new StringBuilder();
        foreach (var d in shown)
        {
            text.AppendLine($"decision {d.Decision} t{d.Turn} {d.Step} seat {d.Seat} [{d.Kind}] {Redact(d.Prompt)} -> {Redact(d.Chosen)} ({d.Ms} ms)");
            foreach (var p in d.Plans?.Take(Math.Max(0, plans)) ?? [])
                text.AppendLine($"    {p.WinChance:P0} of {p.Rollouts}: {Redact(p.Plan)}");
            if (d.Plans is { } all && all.Count > plans)
                text.AppendLine($"    … {all.Count - plans} more plans");
        }
        return text.ToString();
    }

    [McpServerTool(Name = "decisions", ReadOnly = true), Description("Decisions from the game's log file, newest last, the player's as well as the bot's: who decided, the prompt, the recorded answer, whether it was answered automatically (stops, obvious choices).")]
    public string Decisions(
        [Description("How many at most.")] int count = 20,
        [Description("Only this seat's.")] int? seat = null,
        [Description("Leave out the ones answered automatically.")] bool skipAutomatic = true)
    {
        var (match, _) = Current();
        if (match.FlushedLog() is not { } path || !File.Exists(path))
            return "No game log yet.";
        var found = new List<string>();
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
            while (reader.ReadLine() is { } line)
            {
                if (!line.Contains("\"decision\""))
                    continue;
                var node = JsonNode.Parse(line);
                var d = node?["decision"] ?? node;
                if (d?["prompt"] is null || seat is int only && (int?)d["seat"] != only || skipAutomatic && (bool?)d["auto"] == true)
                    continue;
                found.Add($"decision {d["n"]} seat {d["seat"]}{((bool?)d["auto"] == true ? " (auto)" : "")} [{d["kind"]}] {d["prompt"]?["text"]} -> {d["response"]?.ToJsonString()} ({d["ms"]} ms)");
            }
        return found.Count == 0 ? "None." : string.Join("\n", found.TakeLast(Math.Max(1, count)));
    }

    // ---- Playtesting: the assistant plays its seat (DuelAssistant.Playtest). ----

    [McpServerTool(Name = "next_decision"), Description("Playtesting only: waits for your next decision (up to the given seconds; the bot may be thinking) and returns the board and the decision with its numbered options.")]
    public async Task<string> NextDecision([Description("How long to wait, in seconds (1-120).")] int waitSeconds = 60)
    {
        var (match, seat) = Current();
        var assistant = Playtester(match, seat);
        return await Await(match, seat, assistant, Math.Clamp(waitSeconds, 1, 120));
    }

    [McpServerTool(Name = "decide"), Description("Playtesting only: answers the decision with this seq, then waits for the next one and returns it (or says to stop). Give the field the decision asks for: index (action, choose), picks (targets, bottom, attackers, blockers: the pick numbers listed), yes (mulligan: true keeps; yes/no), number, name (a card name, where a choose decision takes any), or cancel (back out of a spell's targets).")]
    public async Task<string> Decide(
        [Description("The decision's seq, as listed.")] long seq,
        [Description("The option's index (action, choose).")] int? index = null,
        [Description("The pick numbers chosen (targets, bottom, attackers, blockers).")] int[] picks = null,
        [Description("Yes or no (mulligan: true keeps the hand).")] bool? yes = null,
        [Description("The number chosen (number).")] int? number = null,
        [Description("Back out of the spell or ability whose targets are being chosen.")] bool cancel = false,
        [Description("A card name, for a choose decision that takes any card's name (\"Name a nonland card\").")] string name = null,
        [Description("Attackers only: for each pick in order, the listed defender it attacks (a planeswalker or battle); the player where left out.")] int[] at = null)
    {
        var (match, seat) = Current();
        var assistant = Playtester(match, seat);
        var human = match.Human(seat) ?? throw new McpException("This seat isn't played from the screen.");
        if (human.Pending is not { } prompt || prompt.Seq != seq)
            return "That decision isn't pending any more (the player may have answered it).\n" + await Await(match, seat, assistant, 30);
        try
        {
            human.Answer(PlaytestText.Answer(prompt, index, picks, yes, number, cancel, name, at));
        }
        catch (ArgumentException ex)
        {
            throw new McpException(ex.Message);
        }
        assistant.Decided();
        // The answer is taken on the game's thread; give it a moment before looking for the next decision.
        for (var i = 0; i < 50 && human.Pending?.Seq == seq; i++)
            await Task.Delay(20);
        return await Await(match, seat, assistant, 90);
    }

    DuelAssistant Playtester(Match match, int seat) =>
        assistants.Existing(match.Id, seat) is { Playing: true } assistant ? assistant
        : throw new McpException("You aren't playtesting now: the player has paused or stopped you. Stop here and wait for them.");

    /// <summary>The next decision for the seat, or why there won't be one: paused, the game over, a stretch of play finished.</summary>
    static async Task<string> Await(Match match, int seat, DuelAssistant assistant, int seconds)
    {
        var human = match.Human(seat);
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            if (!assistant.Playing)
                return "The player paused you. Stop here: say in a sentence where things stand, and wait.";
            var status = match.Status();
            if (status.Phase != "playing")
                return $"The match is {status.Phase}" + (status.Games.LastOrDefault() is { } g ? $" (game {g.GameNumber}: {(g.WinnerSeat == seat ? "you won" : g.WinnerSeat is null ? "drawn" : "you lost")}, {g.Reason})" : "") + ". Stop here and sum up what you found.";
            // A playtester plays from what its player may see.
            if (human?.Pending is { } prompt && match.PlayerView(seat) is { } view)
            {
                if (assistant.StretchDone(view.Turn))
                    return PlaytestPrompt.StretchDone(view.Turn, assistant.CheckIns);
                return PlaytestText.Board(view) + "\n" + PlaytestText.Decision(view, prompt);
            }
            if (DateTime.UtcNow > until)
                return "No decision for you yet (the bot is still thinking, or the game is between steps). Call next_decision again.";
            await Task.Delay(100);
        }
    }

    [McpServerTool(Name = "card", ReadOnly = true), Description("A card's rules as the engine has them: its text line by line, with the IR each line lowered to, and whether the engine can run it.")]
    public string Card([Description("The card's name.")] string name)
    {
        if (decks.Rules(name) is not { } found)
            return $"No card named \"{name}\" in the corpus." + (decks.Suggest(name) is { Count: > 0 } close ? $" Did you mean: {string.Join(", ", close)}?" : "");
        return (found.Runnable ? "" : "(The engine can't run this card.)\n") + JsonSerializer.Serialize(found.Rules, Json);
    }

    [McpServerTool(Name = "reports", ReadOnly = true), Description("Bug reports filed already, newest first (title, kind, status), to avoid filing the same one twice.")]
    public string Reports([Description("How many at most.")] int count = 25)
    {
        var all = BugReports.List(settings.ReportsFolder).Take(Math.Max(1, count)).ToList();
        return all.Count == 0 ? "No reports." : string.Join("\n", all.Select(x => $"{x.File}: [{x.Category}, {x.Status}] {x.Title}"));
    }

    [McpServerTool(Name = "file_report"), Description("Files a bug report about this game, saved with the whole state and log as they are now and this conversation. Only when the player asks, or while playtesting, when you've found a bug. Returns the report's file name.")]
    public string FileReport(
        [Description("A title that names the problem.")] string title,
        [Description("What happened (turn, cards, log line numbers) and what should have happened, and why.")] string description,
        [Description("engine, bot or interface.")] string category)
    {
        var (match, seat) = Current();
        var client = JsonSerializer.SerializeToElement(new { via = "assistant", chat = assistants.Existing(match.Id, seat)?.Transcript() }, Json);
        try
        {
            var saved = match.ReportBug(seat, new BugReportInput(title, description, category, client), Playtesting(match, seat) ? DuelAssistant.PlaytestSource : null);
            return $"Filed: {saved.File}";
        }
        catch (ArgumentException ex)
        {
            throw new McpException(ex.Message);
        }
    }
}
