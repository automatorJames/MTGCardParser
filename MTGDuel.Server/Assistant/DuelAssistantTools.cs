using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Playtest;

namespace MTGDuel.Server.Assistant;

/// <summary>
/// The debug assistant's view of its match, and the playtest protocol (tools/playtest/PROTOCOL.md), as MCP tools served at
/// <c>/mcp</c>. Which match and seat come from the headers the client's MCP config sends (<see cref="DuelAssistant"/> writes
/// it), or from the URL's query (<c>/mcp?match=…&amp;seat=0&amp;role=play</c>) for a client that can't send headers, so the
/// tools take no match id. The role (play or audit) picks the tools a client is shown (<see cref="PlaytestProtocol.Tools"/>).
/// Everything here reads, except deciding, noting and filing.
/// </summary>
[McpServerToolType]
public sealed class DuelAssistantTools(IHttpContextAccessor http, MatchRegistry matches, AssistantRegistry assistants, DeckCatalog decks, DuelSettings settings,
    PlaytestSessions sessions, CardCatalog cards)
{
    public const string MatchHeader = "X-Duel-Match", SeatHeader = "X-Duel-Seat";

    /// <summary>A request's value from its header or, failing that, the URL's query.</summary>
    public static string Value(HttpContext context, string header, string query)
    {
        var request = context?.Request;
        if (request is null)
            return null;
        var value = request.Headers[header].ToString();
        return string.IsNullOrEmpty(value) ? request.Query[query].ToString() : value;
    }

    /// <summary>The client's role: play, audit, or null (every tool).</summary>
    public static string RoleOf(HttpContext context) => Value(context, PlaytestProtocol.RoleHeader, "role") is { Length: > 0 } role ? role.ToLowerInvariant() : null;

    string Role => RoleOf(http.HttpContext);

    static readonly JsonSerializerOptions Json = new(EventJson.Options) { WriteIndented = false };

    (Match Match, int Seat) Current()
    {
        var context = http.HttpContext ?? throw new McpException("No request to read the match from.");
        var id = Value(context, MatchHeader, "match");
        if (!int.TryParse(Value(context, SeatHeader, "seat"), out var seat))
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
        [Description("Only this kind of decision: action, targets, attackers, blockers, yesno, choose, number, divide, mulligan, bottom.")] string kind = null,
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

    // ---- Playtesting: the seat played through these tools (DuelAssistant.Playtest; tools/playtest). ----

    [McpServerTool(Name = "next_decision"), Description("Playtest: waits for your next decision and returns it. Output: what changed since your previous decision (new log lines \"#index text\", life and counts \"a->b\", permanents \"+\" entered, \"-\" left (-> zone), \"~\" changed (shown as now), your hand \"+card -card\", the stack), then \"DECISION seq=N kind: text\", numbered options and \"answer: field\". A permanent reads \"#id Name P/T [keywords] T(apped) sick dmgN counter:n atk blk#id on#id\". The first decision of a game shows the whole board. Mana is paid for you; decisions with one possible answer are answered for you and listed as auto-answered. Answer with decide. Stop when a result says GAME OVER or STRETCH DONE.")]
    public async Task<string> NextDecision(
        [Description("How long to wait, in seconds (1-120).")] int waitSeconds = 60,
        [Description("Show the whole board instead of what changed.")] bool full = false)
    {
        var (match, seat) = Current();
        var assistant = Playtester(match, seat);
        return await Await(match, seat, assistant, Math.Clamp(waitSeconds, 1, 120), full);
    }

    [McpServerTool(Name = "decide"), Description("Playtest: answers decision seq with the field its \"answer:\" line names, then waits for and returns your next decision (as next_decision). Fields: index (action, choose), picks (targets, bottom, attackers, blockers: option numbers; [] for none), at (attackers: per pick, the \"at\" option it attacks; default the player), yes (yes/no; mulligan: true keeps), number, amounts (divide: the damage for each listed creature), name (a card name where any may be named), cancel (back out of a spell's targets). Play sensibly but quickly: the goal is finding engine bugs, not winning.")]
    public async Task<string> Decide(
        [Description("The decision's seq, as listed.")] long seq,
        [Description("The option's index (action, choose).")] int? index = null,
        [Description("The pick numbers chosen (targets, bottom, attackers, blockers).")] int[] picks = null,
        [Description("Yes or no (mulligan: true keeps the hand).")] bool? yes = null,
        [Description("The number chosen (number).")] int? number = null,
        [Description("Back out of the spell or ability whose targets are being chosen.")] bool cancel = false,
        [Description("A card name, for a choose decision that takes any card's name (\"Name a nonland card\").")] string name = null,
        [Description("Attackers only: for each pick in order, the listed defender it attacks (a planeswalker or battle); the player where left out.")] int[] at = null,
        [Description("Optional, with index: the start of the chosen option's text as you read it (\"Cast Mulldrifter\"); the answer is refused if that index now says something else.")] string expect = null,
        [Description("The damage for each listed creature, in order (divide); left out: as suggested.")] int[] amounts = null)
    {
        var (match, seat) = Current();
        var assistant = Playtester(match, seat);
        var human = match.Human(seat) ?? throw new McpException("This seat isn't played from the screen.");
        if (human.Pending is not { } prompt || prompt.Seq != seq)
            return "That decision isn't pending any more (the player may have answered it).\n" + await Await(match, seat, assistant, 30, false);
        try
        {
            human.Answer(PlaytestText.Answer(prompt, index, picks, yes, number, cancel, name, at, expect, amounts));
        }
        catch (ArgumentException ex)
        {
            throw new McpException(ex.Message);
        }
        assistant.Decided();
        // The answer is taken on the game's thread; give it a moment before looking for the next decision.
        for (var i = 0; i < 50 && human.Pending?.Seq == seq; i++)
            await Task.Delay(20);
        return await Await(match, seat, assistant, 90, false);
    }

    [McpServerTool(Name = "board", ReadOnly = true), Description("Playtest: the whole board as you may see it now (each player's life and counts, your hand, every permanent one per line, graveyards, exile, the stack), in the format next_decision uses.")]
    public string Board()
    {
        var (match, seat) = Current();
        return View(match, seat) is { } view ? CompactText.Board(view) : "No game in progress.";
    }

    [McpServerTool(Name = "note"), Description("Playtest: records a suspicion for the auditor in one line, costing you nothing more: anything that looked wrong (a card doing more or less than its text, a missing trigger, wrong damage or life, an illegal option offered or a legal one missing, a bot misplay). Give the #index of the log line it's about. Don't investigate: the auditor reads the whole game with every card's text after it ends.")]
    public string Note(
        [Description("One line: the card, what happened, what you expected.")] string text,
        [Description("The #index of the log line it's about; omit for the latest.")] int? logIndex = null)
    {
        var (match, seat) = Current();
        if (string.IsNullOrWhiteSpace(text))
            throw new McpException("A note needs its text.");
        var (_, _, lines) = match.Snapshot(seat);
        var index = logIndex ?? (lines.Count > 0 ? lines[^1].Index : 0);
        var note = sessions.For(match.Id, seat).Note(match.Status().GameNumber, match.CurrentTurn, index, text);
        return $"Noted (#{note.LogIndex}).";
    }

    [McpServerTool(Name = "notes", ReadOnly = true), Description("Audit: the playtester's notes on this match: game, turn, log index and the suspicion.")]
    public string Notes()
    {
        var (match, seat) = Current();
        var notes = sessions.For(match.Id, seat).Notes;
        return notes.Count == 0 ? "No notes." : string.Join("\n", notes.Select(n => $"g{n.Game} t{n.Turn} #{n.LogIndex}: {n.Text}"));
    }

    [McpServerTool(Name = "invariants", ReadOnly = true), Description("Audit: what the server's invariant checks (no AI) found in this match: state-based actions not applied at priority, zone lists out of step, illegal blocks or attacks. high: nothing in the rules allows it; medium: a rare card could, so check the cards.")]
    public string InvariantFindings()
    {
        var (match, _) = Current();
        var found = match.Invariants?.Findings ?? [];
        return found.Count == 0 ? (match.Invariants is null ? "The checks aren't running on this match." : "Nothing found.")
            : string.Join("\n", found.Select(f => $"[{f.Confidence}] {f.Check} g{f.Game} t{f.Turn} {f.Step} #{f.LogIndex}: {f.Text}"));
    }

    [McpServerTool(Name = "audit_bundle", ReadOnly = true), Description("Audit: the game to audit, in parts: the playtester's notes, the invariant findings, then the digest (every card's printed text; each turn's board; the log; each spell or ability resolving with its targets and the changes it made). Read every part, starting with 1; the first line of each says how many there are.")]
    public string AuditBundleTool(
        [Description("The part, from 1.")] int part = 1,
        [Description("The game of the match (default: the latest).")] int? game = null)
    {
        var (match, seat) = Current();
        var status = match.Status();
        var number = game ?? Math.Max(1, status.GameNumber);
        var log = status.Games.FirstOrDefault(x => x.GameNumber == number)?.LogPath ?? (number == status.GameNumber ? match.FlushedLog() : null);
        var session = sessions.For(match.Id, seat);
        var bundle = session.Bundle(number, log, () => AuditBundle.Build(match, number, log, session.Notes, match.Invariants?.Findings ?? [], decks, cards));
        var parts = AuditBundle.Parts(bundle);
        if (part < 1 || part > parts.Count)
            return $"There are {parts.Count} parts.";
        return $"[part {part} of {parts.Count}]\n" + parts[part - 1];
    }

    [McpServerTool(Name = "protocol", ReadOnly = true), Description("The playtest protocol's version and your role's tools.")]
    public string Protocol() =>
        $"protocol {PlaytestProtocol.Version}; role {Role ?? "(none: every tool)"}" + (Role is { } role && PlaytestProtocol.Tools.TryGetValue(role, out var tools) ? $"; tools: {string.Join(", ", tools)}" : "");

    DuelAssistant Playtester(Match match, int seat) =>
        assistants.Existing(match.Id, seat) is { Playing: true } assistant ? assistant
        : throw new McpException("You aren't playtesting now: the player has paused or stopped you. Stop here and wait for them.");

    /// <summary>
    /// The next decision for the seat, or why there won't be one: paused, the game over, a stretch of play finished.
    /// Decisions with one possible answer are answered here (<see cref="AutoAnswer"/>) as the session allows.
    /// </summary>
    async Task<string> Await(Match match, int seat, DuelAssistant assistant, int seconds, bool full)
    {
        var human = match.Human(seat);
        var session = sessions.For(match.Id, seat);
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            if (!assistant.Playing)
                return "The player paused you. Stop here: say in a sentence where things stand, and wait.";
            var status = match.Status();
            if (status.Phase != "playing")
                return session.Final(match.Snapshot(seat).Item3, status.GameNumber) + $"GAME OVER: the match is {status.Phase}" + (status.Games.LastOrDefault() is { } g ? $" (game {g.GameNumber}: {(g.WinnerSeat == seat ? "you won" : g.WinnerSeat is null ? "drawn" : "you lost")}, {g.Reason})" : "") + ". Stop here.";
            // A playtester plays from what its player may see.
            if (human?.Pending is { } prompt && match.PlayerView(seat) is { } view)
            {
                if (assistant.StretchDone(view.Turn))
                    return PlaytestPrompt.StretchDone(view.Turn, assistant.CheckIns);
                if (session.StretchDone(view.Turn))
                    return $"STRETCH DONE: turn {view.Turn} has begun. Stop here and reply with one line; the game goes on in a new session.";
                if (session.Auto == AutoAnswerMode.Trivial && AutoAnswer.Trivial(prompt) is { } auto)
                {
                    human.Answer(auto.Answer);
                    session.Answered(auto.Why);
                    for (var i = 0; i < 100 && human.Pending?.Seq == prompt.Seq; i++)
                        await Task.Delay(10);
                    continue;
                }
                var (_, _, lines) = match.Snapshot(seat);
                return session.Render(view, prompt, lines, status.GameNumber, full);
            }
            if (DateTime.UtcNow > until)
                return "No decision for you yet (the bot is still thinking, or the game is between steps). Call next_decision again.";
            await Task.Delay(100);
        }
    }

    [McpServerTool(Name = "card", ReadOnly = true), Description("A card's printed text (cost, type, power/toughness, Oracle text) and its lines as the engine reads them (each marked if the engine can't run it). ir=true adds the rules IR each line lowered to, as JSON.")]
    public string Card([Description("The card's name.")] string name, [Description("Include the lowered IR (long).")] bool ir = false)
    {
        if (decks.Rules(name) is not { } found)
            return $"No card named \"{name}\" in the corpus." + (decks.Suggest(name) is { Count: > 0 } close ? $" Did you mean: {string.Join(", ", close)}?" : "");
        if (ir)
            return (found.Runnable ? "" : "(The engine can't run this card.)\n") + JsonSerializer.Serialize(found.Rules, Json);
        var text = new StringBuilder();
        if (cards.Lookup([name]).TryGetValue(name, out var entry) && entry.TryGetProperty("faces", out var faces))
            foreach (var f in faces.EnumerateArray())
            {
                string Get(string key) => f.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                text.AppendLine($"{Get("name")} {Get("manaCost")} | {Get("typeLine")}{(Get("power") is { } p ? $" | {p}/{Get("toughness")}" : "")}{(Get("loyalty") is { } l ? $" | loyalty {l}" : "")}");
                if (Get("oracleText") is { Length: > 0 } oracle)
                    text.AppendLine(oracle);
            }
        else
            // A card the art catalog doesn't have: its text as the corpus has it, line by line.
            foreach (var face in found.Rules.Faces)
            {
                var info = face.Info;
                text.AppendLine($"{face.Name} {info?.ManaCost} | {face.Types}{(info?.Power is { } p ? $" | {p}/{info.Toughness}" : "")}{(info?.Loyalty is { } l ? $" | loyalty {l}" : "")}");
                foreach (var line in face.Lines)
                    text.AppendLine(line.Text);
            }
        if (!found.Runnable)
            text.AppendLine("ENGINE: can't run this card (some line isn't understood):");
        foreach (var face in found.Rules.Faces)
            foreach (var line in face.Lines.Where(x => !x.EngineClosed))
                text.AppendLine($"  not understood: \"{line.Text}\"");
        return text.ToString().TrimEnd();
    }

    [McpServerTool(Name = "reports", ReadOnly = true), Description("Bug reports filed already, newest first (file: [kind, status] title), to avoid filing the same one twice.")]
    public string Reports([Description("How many at most.")] int count = 25, [Description("Only those whose title has this text (any case).")] string search = null)
    {
        var all = BugReports.List(settings.ReportsFolder).Where(x => string.IsNullOrWhiteSpace(search) || x.Title?.Contains(search, StringComparison.OrdinalIgnoreCase) == true).Take(Math.Max(1, count)).ToList();
        return all.Count == 0 ? "No reports." : string.Join("\n", all.Select(x => $"{x.File}: [{x.Category}, {x.Status}] {x.Title}"));
    }

    [McpServerTool(Name = "file_report"), Description("Files a bug report about this game (saved with the state, the log and its position). Playtest and audit reports must give: category (engine: a rule or card text applied wrongly, or a legal play missing; bot: a clear misplay a competent player wouldn't make; interface: the text, options or log misleading), title (the card and the symptom), logIndex (the #index where it shows), cards (engine: the card names, separated by ';'), expected (what the text or rules say, quoted), actual (what happened). A likely duplicate of a filed report is refused with its name; force=true files it anyway. One bug per report; no guesses or close strategic calls.")]
    public string FileReport(
        [Description("A title that names the card and the problem.")] string title,
        [Description("engine, bot or interface.")] string category,
        [Description("More detail: turns, other log indices, reasoning (optional when expected and actual say it all).")] string description = null,
        [Description("The #index of the log line where the bug shows.")] int? logIndex = null,
        [Description("The cards involved, separated by ';'.")] string cards = null,
        [Description("What the card text or rules say should have happened.")] string expected = null,
        [Description("What the game did instead.")] string actual = null,
        [Description("File even though it looks like a report already filed.")] bool force = false)
    {
        var (match, seat) = Current();
        var role = Role;
        var playtesting = Playtesting(match, seat) || role is PlaytestProtocol.Play or PlaytestProtocol.Audit;
        var names = ReportCheck.Cards(cards);
        var kind = BugReportKinds.Parse(category) ?? throw new McpException("category: engine, bot or interface.");
        if (playtesting)
        {
            var (total, _) = match.Events(0, 0);
            if (ReportCheck.Problems(kind, title, logIndex, names, expected, actual, total, x => decks.Rules(x) is not null) is { } problems)
                throw new McpException(problems);
            if (!force && ReportCheck.Duplicates(title, names, BugReports.List(settings.ReportsFolder)) is { Count: > 0 } alike)
                return "Not filed: it looks like " + string.Join("; ", alike.Select(x => $"{x.File} [{x.Status}] \"{x.Title}\"")) + ". If it's a different bug, file again with force=true.";
        }
        var words = new StringBuilder();
        if (names.Count > 0)
            words.AppendLine($"Cards: {string.Join("; ", names)}");
        if (logIndex is int at)
            words.AppendLine($"Log: #{at}");
        if (!string.IsNullOrWhiteSpace(expected))
            words.AppendLine($"Expected: {expected.Trim()}");
        if (!string.IsNullOrWhiteSpace(actual))
            words.AppendLine($"Actual: {actual.Trim()}");
        if (!string.IsNullOrWhiteSpace(description))
            words.Append(words.Length > 0 ? "\n" + description.Trim() : description.Trim());
        var client = JsonSerializer.SerializeToElement(new
        {
            via = role is null ? "assistant" : $"playtest-{role}",
            protocol = PlaytestProtocol.Version,
            structured = new { logIndex, cards = names, expected, actual },
            chat = assistants.Existing(match.Id, seat)?.Transcript(),
        }, Json);
        var source = role == PlaytestProtocol.Audit ? MTGDuel.Server.Audit.GameAuditor.Source : playtesting ? DuelAssistant.PlaytestSource : null;
        // Who filed it: the agent the runner named for the role (its platform, model and effort), or the duel screen's assistant.
        var agent = role is null ? null : sessions.Existing(match.Id, seat)?.AgentOf(role);
        var extra = new JsonObject
        {
            ["agent"] = agent is not null ? new JsonObject { ["platform"] = agent.Platform, ["model"] = agent.Model, ["effort"] = agent.Effort, ["role"] = role }
                : role is null ? new JsonObject { ["platform"] = "claude-code", ["model"] = assistants.Existing(match.Id, seat)?.State().Model, ["role"] = "assistant" } : null,
        };
        // An auditor reads the finished game: its report is bound to the log line it cites, not to the game's end.
        ReportPosition boundTo = null;
        if (role == PlaytestProtocol.Audit && logIndex is int cited && match.FlushedLog() is { } log && File.Exists(log))
        {
            var (_, _, lines) = match.Snapshot(seat);
            if (lines.LastOrDefault(x => x.Index <= cited) is { } line)
                boundTo = new ReportPosition(cited, line.Turn, line.Step, cited + 1, BugReports.DecisionsBefore(log, cited));
        }
        try
        {
            var saved = match.ReportBug(seat, new BugReportInput(title, words.ToString().TrimEnd(), kind, client), source, boundTo, extra);
            return $"Filed: {saved.File}";
        }
        catch (ArgumentException ex)
        {
            throw new McpException(ex.Message);
        }
    }
}
