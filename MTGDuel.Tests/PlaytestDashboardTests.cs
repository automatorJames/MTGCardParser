using System.Text.Json;
using System.Text.Json.Nodes;
using MTGDuel.Server;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Playtest;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// The playtest dashboard's server side: orchestrators' heartbeats, runs' state files and how a restart or a stop leaves
/// them, the games and reports it counts, the bugs-per-game trend, a playtested seat's settings surviving a restart, and an
/// audit report bound to the log line it cites.
/// </summary>
public sealed class PlaytestDashboardTests
{
    static string Folder() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "MTGDuelTests", Guid.NewGuid().ToString("N"))).FullName;

    static DuelSettings Settings(string root) => new()
    {
        PlaytestRunsFolder = Path.Combine(root, "runs"), PlaytestsFolder = Path.Combine(root, "playtests"), ReportsFolder = Path.Combine(root, "reports"),
        LogsFolder = Path.Combine(root, "games"), SourceRoot = null,
    };

    [Fact]
    public void An_orchestrator_is_active_while_it_keeps_posting_then_stale_and_is_remembered_across_a_restart()
    {
        var settings = Settings(Folder());
        var orchestrators = new Orchestrators(settings);
        var posted = orchestrators.Post(new OrchestratorPost("Claude Code", "claude-code", "opus", "running batch 1024", StaleAfterSeconds: 60));
        Assert.Equal("active", posted.State);
        orchestrators.Post(new OrchestratorPost("Claude Code", Activity: "fixing round 1024"));

        // Another server (a restart) reads the same file.
        var again = new Orchestrators(settings).All().Single();
        Assert.Equal("fixing round 1024", again.Activity);
        Assert.Equal("opus", again.Model);
        Assert.Equal(["running batch 1024", "fixing round 1024"], again.Recent!.Select(x => x.Text));
        Assert.Equal("stale", (again with { LastSeenUtc = DateTime.UtcNow.AddMinutes(-2) }).State);

        Assert.Equal("signed-off", orchestrators.Post(new OrchestratorPost("Claude Code", SignOff: true)).State);
        Assert.Throws<ArgumentException>(() => orchestrators.Post(new OrchestratorPost(" ")));
    }

    static void WriteRun(DuelSettings settings, string id, string status, int pid, int games, bool resume, params (string Match, string Phase)[] played)
    {
        Directory.CreateDirectory(settings.PlaytestRunsFolder);
        // As the runner (tools/playtest/playtest.py) writes it.
        var state = new
        {
            id, pid, duel = "http://localhost:5385", root = settings.PlaytestsFolder, startedBy = new { kind = "orchestrator", name = "Claude Code" },
            settings = new { games, parallel = 2, player = "codex", playerModel = "gpt-6.2-sol", playerEffort = "low", auditor = "deepseek", auditorModel = (string)null, auditorEffort = "high", noAudit = false, batch = 1024, stops = "lean", stretch = 4, resume, tags = Array.Empty<string>() },
            status, startedUtc = "2026-12-20T10:00:00Z", updatedUtc = "2026-12-20T10:05:00Z",
            games = played.Select((x, i) => new { number = i + 1, match = x.Match, mine = "lib/a", theirs = "lib/b", phase = x.Phase, startedUtc = "2026-12-20T10:00:00Z", reports = 1 }).ToList(),
            events = Array.Empty<object>(),
        };
        File.WriteAllText(Path.Combine(settings.PlaytestRunsFolder, id + ".json"), JsonSerializer.Serialize(state));
    }

    [Fact]
    public void A_run_whose_runner_died_with_the_server_loses_its_games_in_flight_and_is_marked_interrupted()
    {
        var settings = Settings(Folder());
        var stopped = new List<string>();
        var runs = new PlaytestRuns(settings, stopped.Add) { SelfUrl = "http://localhost:5385" };
        // A process id no process has: the runner is gone. It asked not to be resumed.
        WriteRun(settings, "r1", "running", int.MaxValue - 7, games: 5, resume: false, ("m1", "done"), ("m2", "playing"), ("m3", "auditing"));
        // Another server's run (another port) is left alone.
        WriteRun(settings, "r2", "running", int.MaxValue - 7, games: 5, resume: false, ("m4", "playing"));
        File.WriteAllText(Path.Combine(settings.PlaytestRunsFolder, "r2.json"), File.ReadAllText(Path.Combine(settings.PlaytestRunsFolder, "r2.json")).Replace("5385", "5390"));

        var said = runs.Recover();

        Assert.Equal(["r1: interrupted"], said);
        var run = runs.Get("r1");
        Assert.Equal("interrupted", run.Status);
        Assert.Equal(["done", "interrupted", "interrupted"], run.Games.Select(x => x.Phase));
        Assert.Equal(["m2", "m3"], stopped);
        Assert.Contains("2 games in flight were interrupted", run.Events.Last().Text);
        Assert.Equal("orchestrator", run.StartedBy.Kind);
        Assert.Equal("codex", run.Settings.Player);
        Assert.Equal("running", runs.Get("r2").Status);
    }

    [Fact]
    public void Stopping_a_run_lets_it_finish_or_ends_it_at_once_with_its_matches()
    {
        var settings = Settings(Folder());
        var stopped = new List<string>();
        var runs = new PlaytestRuns(settings, stopped.Add);
        WriteRun(settings, "r1", "running", 0, games: 0, resume: true, ("m1", "playing"));

        Assert.Equal("stopping", runs.Stop("r1", now: false).Status);
        Assert.Equal("finish", File.ReadAllText(runs.StopPath("r1")));
        Assert.Empty(stopped);

        var now = runs.Stop("r1", now: true);
        Assert.Equal("stopped", now.Status);
        Assert.Equal("now", File.ReadAllText(runs.StopPath("r1")));
        Assert.Equal(["m1"], stopped);
        Assert.Equal("stopped", now.Games.Single().Phase);
        Assert.Null(runs.Stop("no-such-run", now: true));

        // A match its finished run left playing (the stop came while the server was resuming) is put away; one of a live run isn't.
        Assert.True(runs.StopOrphan("m9", "r1"));
        WriteRun(settings, "r3", "running", 0, games: 1, resume: true);
        Assert.False(runs.StopOrphan("m10", "r3"));
        Assert.False(runs.StopOrphan("m11", null));
        Assert.Equal(["m1", "m9"], stopped);
        Assert.Null(runs.Get("../escape"));
    }

    [Fact]
    public void A_run_with_a_bad_setting_isnt_started()
    {
        var settings = Settings(Folder());
        settings.PlaytestRunner = Path.Combine(Folder(), "playtest.py");
        File.WriteAllText(settings.PlaytestRunner, "");
        var runs = new PlaytestRuns(settings, _ => { });
        Assert.Throws<ArgumentException>(() => runs.Start(new RunSettings(Player: "codex; rm -rf"), new RunStarter("human")));
        Assert.Throws<ArgumentException>(() => runs.Start(new RunSettings(Parallel: 40), new RunStarter("human")));
        settings.PlaytestRunner = Path.Combine(Folder(), "missing.py");
        Assert.Throws<InvalidOperationException>(() => runs.Start(new RunSettings(), new RunStarter("human")));
    }

    static void WriteReport(DuelSettings settings, string file, string match, string source, string status, DateTime created, string[] cards = null, object agent = null, string model = null)
    {
        Directory.CreateDirectory(settings.ReportsFolder);
        var report = new JsonObject
        {
            ["title"] = $"{file} title", ["description"] = cards is null ? "Something went wrong." : $"Cards: {string.Join("; ", cards)}\nExpected: x", ["category"] = "engine",
            ["source"] = source, ["status"] = status, ["createdUtc"] = created, ["position"] = new JsonObject { ["matchId"] = match, ["turn"] = 3 },
            ["agent"] = agent is null ? null : JsonSerializer.SerializeToNode(agent), ["model"] = model,
        };
        File.WriteAllText(Path.Combine(settings.ReportsFolder, file + ".json"), report.ToJsonString());
    }

    static void WriteGame(DuelSettings settings, string match, DateTime finished, bool ended, object manifest = null)
    {
        Directory.CreateDirectory(Path.Combine(settings.PlaytestsFolder, match));
        Directory.CreateDirectory(settings.LogsFolder);
        var log = Path.Combine(settings.LogsFolder, $"{finished:yyyyMMdd-HHmmss}-{match}-g1.jsonl");
        File.WriteAllLines(log, ["{\"type\":\"game\",\"matchId\":\"" + match + "\",\"engineCommit\":\"abc123\"}", "{\"type\":\"events\",\"from\":0,\"events\":[]}", ended ? "{\"type\":\"end\",\"turns\":9}" : "{\"type\":\"decision\",\"n\":0}"]);
        File.SetLastWriteTimeUtc(log, finished);
        if (manifest is not null)
            File.WriteAllText(Path.Combine(settings.PlaytestsFolder, match, "game.json"), JsonSerializer.Serialize(manifest));
    }

    [Fact]
    public void The_games_counted_are_the_runners_finished_ones_and_older_games_whose_log_reached_its_end()
    {
        var settings = Settings(Folder());
        var day = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        WriteGame(settings, "aaaa000001", day, ended: true);
        WriteGame(settings, "aaaa000002", day, ended: false);
        WriteGame(settings, "aaaa000003", day.AddDays(1), ended: false, new
        {
            match = "aaaa000003", run = "r1", batch = 1024, player = "codex", playerModel = "gpt-6.2-sol", playerEffort = "low", auditor = "deepseek", auditorModel = "deepseek-flash",
            finishedUtc = "2026-12-19T12:00:00Z", play = new { seconds = 600, inputTokens = 1000, cacheReadTokens = 9000, outputTokens = 500 }, audit = new { seconds = 120, inputTokens = 100, outputTokens = 50 },
            server = new { tools = new Dictionary<string, object> { ["play/decide"] = new { calls = 3, chars = 1200 } } },
        });

        var games = new PlaytestStats(settings).Games();

        Assert.Equal(["aaaa000001", "aaaa000003"], games.Select(x => x.Match));
        Assert.Equal("abc123", games[0].Commit);
        var runner = games[1];
        Assert.Equal(("codex", "gpt-6.2-sol", 1024), (runner.Player, runner.PlayerModel, runner.Batch));
        Assert.Equal(10_500, runner.PlayTokens);
        Assert.Equal(10, runner.PlayMinutes);
        Assert.Equal(1200, runner.ToolChars);
    }

    [Fact]
    public void Reports_per_game_are_bucketed_by_day_or_batch_and_count_who_filed_them()
    {
        var day = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        PlaytestGame Game(string match, DateTime at, int? batch = null) => new(match, at, true, "c1", null, batch, null, null, null, null, null, null, null, null, null, null, null, null, null, null);
        PlaytestStats.JsonReport Report(string match, string source) => new("f", "t", "engine", "open", source, day, null, match, 1, [], null, null, null, null, null, "", null);
        var games = new[] { Game("g1", day), Game("g2", day.AddMinutes(30)), Game("g3", day.AddDays(1), batch: 1030), Game("g4", day.AddDays(1).AddMinutes(5), batch: 1030) };
        var reports = new[] { Report("g1", "ai-playtest"), Report("g1", "ai-audit"), Report("g2", "invariant"), Report("g3", "ai-audit"), Report("human-match", null) };

        var daily = PlaytestStats.Trend(games, reports, null, "day");
        Assert.Equal(["2026-12-18", "2026-12-19"], daily.Select(x => x.Label));
        Assert.Equal((2, 1, 1, 1), (daily[0].Games, daily[0].Playtest, daily[0].Audit, daily[0].Invariant));
        Assert.Equal((2, 0, 1), (daily[1].Games, daily[1].Playtest, daily[1].Audit));

        var batches = PlaytestStats.Trend(games, reports, null, "batch");
        Assert.Equal(["games of 2026-12-18 12:00", "batch 1030"], batches.Select(x => x.Label));

        Assert.Single(PlaytestStats.Trend(games, reports, day.AddHours(12), "day"));
    }

    [Fact]
    public void A_report_says_who_filed_it_from_its_own_record_or_its_games_runner_or_unknown()
    {
        var settings = Settings(Folder());
        var day = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        WriteReport(settings, "new", "m1", "ai-audit", "open", day, ["Lightning Bolt", "Shock"], new { platform = "deepseek", model = "deepseek-flash", effort = "high", role = "audit" });
        WriteReport(settings, "old-audit", "m2", "ai-audit", "reopened", day, model: "opus");
        WriteReport(settings, "from-runner", "m3", "ai-playtest", "open", day);
        WriteReport(settings, "mystery", "m4", "ai-playtest", "open", day);
        WriteReport(settings, "person", "m5", null, "open", day);
        WriteReport(settings, "checks", "m6", "invariant", "open", day);
        WriteReport(settings, "closed", "m7", "ai-audit", "addressed", day);
        var stats = new PlaytestStats(settings);
        var games = new Dictionary<string, PlaytestGame> { ["m3"] = new("m3", day, true, null, null, null, "codex", null, "low", null, null, null, null, null, null, null, null, null, null, null) };

        var open = stats.OpenBugs(stats.Reports(), games).ToDictionary(x => x.File.Replace(".json", ""));

        Assert.Equal(6, open.Count);
        Assert.Equal("deepseek · deepseek-flash", open["new"].Agent);
        Assert.Equal(["Lightning Bolt", "Shock"], open["new"].Cards);
        Assert.Equal("claude-code · opus", open["old-audit"].Agent);
        Assert.Equal("codex · default", open["from-runner"].Agent);
        Assert.Equal("unknown", open["mystery"].Agent);
        Assert.Equal("human", open["person"].Agent);
        Assert.Equal("server checks", open["checks"].Agent);
        Assert.Equal("Something went wrong.", open["person"].Summary);
    }

    [Fact]
    public void A_playtested_seats_settings_lean_stops_and_agents_survive_a_restart()
    {
        var folder = Folder();
        var session = new PlaytestSession("m", 0, folder) { StretchTurns = 4, AutoFileInvariants = true };
        session.Save(x => x with { Stops = "lean", Player = new PlaytestAgent("codex", "gpt-6.2-sol", "low"), Auditor = new PlaytestAgent("deepseek") });

        var resumed = new PlaytestSession("m", 0, folder);

        Assert.Equal("lean", resumed.Settings.Stops);
        Assert.Equal(4, resumed.StretchTurns);
        Assert.True(resumed.AutoFileInvariants);
        Assert.Equal("codex", resumed.AgentOf(PlaytestProtocol.Play).Platform);
        Assert.Equal("deepseek", resumed.AgentOf(PlaytestProtocol.Audit).Platform);
        var stops = PlaytestSessions.StopsFor(MTGDuel.Server.Play.StopSettings.Default, resumed.Settings.Stops);
        Assert.True(stops.AutoPassOwnSpells);
        Assert.Empty(stops.TheirTurn);
        Assert.False(PlaytestSessions.StopsFor(stops, "full").AutoPassOwnSpells);
    }

    [Fact]
    public void An_audit_report_is_bound_to_the_decision_after_its_log_index_and_its_log_copy_ends_there()
    {
        var folder = Folder();
        var log = Path.Combine(folder, "20261220-100000-m-g1.jsonl");
        File.WriteAllLines(log,
        [
            "{\"type\":\"game\",\"matchId\":\"m\"}",
            "{\"type\":\"events\",\"from\":0,\"events\":[1,2,3]}",
            "{\"type\":\"decision\",\"n\":0}",
            "{\"type\":\"events\",\"from\":3,\"events\":[4,5]}",
            "{\"type\":\"decision\",\"n\":1}",
            "{\"type\":\"decision\",\"n\":2}",
            "{\"type\":\"events\",\"from\":5,\"events\":[6,7,8]}",
            "{\"type\":\"decision\",\"n\":3}",
            "{\"type\":\"end\"}",
        ]);

        Assert.Equal(0, BugReports.DecisionsBefore(log, 2));
        Assert.Equal(1, BugReports.DecisionsBefore(log, 3));
        Assert.Equal(3, BugReports.DecisionsBefore(log, 6));

        var saved = BugReports.Write(Path.Combine(folder, "reports"), new JsonObject { ["title"] = "t" }, "m", 1, 2, log, decisions: 1);
        var copy = File.ReadAllLines(Path.Combine(folder, "reports", saved.LogCopy));
        Assert.Equal(4, copy.Length);
        Assert.EndsWith("\"from\":3,\"events\":[4,5]}", copy[^1]);
        Assert.EndsWith("-t2.json", saved.File);
    }

    [Fact]
    public void A_games_cost_is_the_platforms_own_figure_else_its_tokens_at_list_prices_else_unknown()
    {
        var weekdayPeak = new DateTime(2026, 12, 16, 7, 0, 0, DateTimeKind.Utc);  // a Wednesday, 07:00 UTC
        var weekend = new DateTime(2026, 12, 19, 7, 0, 0, DateTimeKind.Utc);      // a Saturday
        Assert.Equal(new PlaytestCosts.Price(4, 5, 0.20, 20), PlaytestCosts.PriceOf("opus", weekend));
        Assert.Equal(PlaytestCosts.PriceOf("opus", weekend), PlaytestCosts.PriceOf("claude-opus-5-5-20261001", weekend));
        Assert.Equal(15, PlaytestCosts.PriceOf("claude-opus-4-1-20250805", weekend)!.Input);
        Assert.Equal(3, PlaytestCosts.PriceOf("claude-sonnet-4-20250514", weekend)!.Input);
        Assert.Equal(2, PlaytestCosts.PriceOf("sonnet[1m]", weekend)!.Input);
        Assert.Equal(8, PlaytestCosts.PriceOf("claude-fable-5-2", weekend)!.Input);
        Assert.Equal(1, PlaytestCosts.PriceOf("claude-haiku-4-5", weekend)!.Input);
        Assert.Equal(0.30, PlaytestCosts.PriceOf("deepseek-flash[1m]", weekdayPeak)!.Input);
        Assert.Equal(0.15, PlaytestCosts.PriceOf("deepseek-flash", weekend)!.Input);
        Assert.Equal(1.98, PlaytestCosts.PriceOf("deepseek-v4-pro", weekend)!.Output);
        Assert.Null(PlaytestCosts.PriceOf("gpt-6.2-sol", weekend));
        Assert.Null(PlaytestCosts.PriceOf(null, weekend));

        JsonElement Usage(object usage) => JsonSerializer.SerializeToElement(usage);
        // Reported by the platform: taken as it is.
        Assert.Equal(new Cost(0.7, false), PlaytestCosts.Of(Usage(new { inputTokens = 10, outputTokens = 10, costUsd = 0.7 }), "deepseek-flash", weekend));
        // Tokens only: priced, off peak (1M uncached input at $0.15, 2M cache reads at $0.003, 1M output at $0.60).
        var estimate = PlaytestCosts.Of(Usage(new { inputTokens = 1_000_000, cacheReadTokens = 2_000_000, outputTokens = 1_000_000 }), "deepseek-flash", weekend);
        Assert.True(estimate!.Estimated);
        Assert.Equal(0.756, estimate.Usd, 6);
        // The model the platform said it ran on wins over the one asked for.
        Assert.Equal(20, PlaytestCosts.Of(Usage(new { outputTokens = 1_000_000, model = "claude-opus-5-5" }), null, weekend)!.Usd, 6);
        // No price for the model, or no tokens: unknown.
        Assert.Null(PlaytestCosts.Of(Usage(new { inputTokens = 5, outputTokens = 5 }), "gpt-6.2-sol", weekend));
        Assert.Null(PlaytestCosts.Of(Usage(new { inputTokens = 0 }), "opus", weekend));
        Assert.Null(PlaytestCosts.Of(default, "opus", weekend));
        Assert.Equal(new Cost(1.5, true), Cost.Sum(new Cost(1, false), null, new Cost(0.5, true)));
        Assert.Null(Cost.Sum(null, null));
    }

    [Fact]
    public void A_runner_games_cost_and_audit_come_from_its_game_json()
    {
        var settings = Settings(Folder());
        var day = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        WriteGame(settings, "bbbb000001", day, ended: true, new
        {
            match = "bbbb000001", player = "deepseek-api", playerModel = "deepseek-flash", auditor = "claude-code", startedUtc = "2026-12-19T11:00:00Z", finishedUtc = "2026-12-19T12:00:00Z",
            play = new { status = "ok", inputTokens = 1_000_000, outputTokens = 0 }, audit = new { status = "ok", outputTokens = 10, costUsd = 0.25, model = "claude-opus-5-5" },
        });
        WriteGame(settings, "bbbb000002", day, ended: true, new
        {
            match = "bbbb000002", player = "codex", playerModel = "gpt-6.2-sol", finishedUtc = "2026-12-19T12:00:00Z", play = new { status = "ok", inputTokens = 100, outputTokens = 10 },
        });
        WriteGame(settings, "bbbb000003", day, ended: true, new
        {
            match = "bbbb000003", player = "codex", finishedUtc = "2026-12-19T12:00:00Z", play = new { status = "ok" }, audit = new { status = "error", error = "timed out" },
        });
        var stats = new PlaytestStats(settings);
        var games = stats.RunnerGames();

        var first = games["bbbb000001"];
        Assert.True(first.Audited);
        Assert.Equal(new Cost(0.15, true), first.Cost!.Play);
        Assert.Equal(new Cost(0.25, false), first.Cost.Audit);
        Assert.Equal(0.40, first.Cost.Total!.Usd, 6);
        Assert.True(first.Cost.Total.Estimated);
        Assert.Equal("claude-opus-5-5", first.Cost.AuditModel);
        Assert.Equal(new DateTime(2026, 12, 19, 11, 0, 0, DateTimeKind.Utc), first.StartedUtc);
        // A model with no price: the tokens show, the cost doesn't; never audited.
        var second = games["bbbb000002"];
        Assert.Null(second.Cost!.Total);
        Assert.Equal(110, second.Cost.PlayTokens);
        Assert.Null(second.AuditStatus);
        Assert.False(games["bbbb000003"].Audited);
        Assert.Equal("error", games["bbbb000003"].AuditStatus);
        // Games() reads the same.
        Assert.Equal(0.40, stats.Games().Single(x => x.Match == "bbbb000001").Cost!.Total!.Usd, 6);
    }

    [Fact]
    public void The_games_offered_for_a_bulk_audit_are_the_unaudited_ones_the_server_still_has_and_no_audit_has_queued()
    {
        var settings = Settings(Folder());
        var day = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        object Manifest(string match, object audit) => new { match, mine = "lib/a", theirs = "lib/b", finishedUtc = "2026-12-19T12:00:00Z", play = new { status = "ok" }, audit };
        WriteGame(settings, "cccc000001", day, true, Manifest("cccc000001", null));                       // never audited
        WriteGame(settings, "cccc000002", day, true, Manifest("cccc000002", new { status = "error" }));  // the audit failed
        WriteGame(settings, "cccc000003", day, true, Manifest("cccc000003", new { status = "ok" }));     // audited
        WriteGame(settings, "cccc000004", day, true, Manifest("cccc000004", null));                       // a restart unloaded it
        WriteGame(settings, "cccc000005", day, true, Manifest("cccc000005", null));                       // a live bulk audit has it
        WriteRun(settings, "r1", "running", 0, games: 2, resume: true, ("cccc000001", "done"), ("cccc000099", "playing"));
        WriteAuditRun(settings, "a1", "running", ("cccc000005", "queued"));
        var runs = new PlaytestRuns(settings, _ => { });
        var all = runs.All();
        var games = new PlaytestStats(settings).RunnerGames();
        var loaded = new HashSet<string> { "cccc000001", "cccc000002", "cccc000003", "cccc000005" };

        var targets = Dashboard.AuditTargets(games, all, loaded);

        Assert.Equal(["cccc000001", "cccc000002"], targets.Select(x => x.Match).Order());
        Assert.Equal("lib/a", targets[0].Mine);
        var phases = Dashboard.AuditPhases(all);
        Assert.Equal("queued", phases["cccc000005"]);
        var run = all.Single(x => x.Id == "r1");
        Assert.Equal("none", Dashboard.AuditState(run, run.Games[0], games["cccc000001"], phases));
        // Its run will audit it once played (the run audits).
        Assert.Equal("pending", Dashboard.AuditState(run, run.Games[1], null, phases));
        var audit = all.Single(x => x.Id == "a1");
        Assert.Equal("queued", Dashboard.AuditState(audit, audit.Games[0], games["cccc000005"], phases));
        Assert.Equal("audited", Dashboard.AuditState(run, new RunGame(3, "cccc000003", Phase: "done"), games["cccc000003"], phases));
        Assert.Equal("failed", Dashboard.AuditState(run, new RunGame(4, "cccc000002", Phase: "done"), games["cccc000002"], phases));
    }

    [Fact]
    public void A_bulk_audit_cut_short_keeps_its_matches_and_isnt_resumed_after_a_restart()
    {
        var settings = Settings(Folder());
        var stopped = new List<string>();
        var runs = new PlaytestRuns(settings, stopped.Add) { SelfUrl = "http://localhost:5385" };
        WriteAuditRun(settings, "a1", "running", ("m1", "done"), ("m2", "auditing"), ("m3", "queued"));

        Assert.Equal(["a1: interrupted"], runs.Recover());

        var run = runs.Get("a1");
        Assert.True(run.IsAudit);
        Assert.Equal("interrupted", run.Status);
        Assert.Equal(["done", "interrupted", "interrupted"], run.Games.Select(x => x.Phase));
        // The matches were played already: left for a later audit, not put away.
        Assert.Empty(stopped);

        settings.PlaytestRunner = Path.Combine(Folder(), "playtest.py");
        File.WriteAllText(settings.PlaytestRunner, "");
        Assert.Throws<ArgumentException>(() => runs.StartAudit([], "claude-code", null, null, 1, new RunStarter("human")));
        Assert.Throws<ArgumentException>(() => runs.StartAudit([new("m1", "a", "b")], "claude-code; rm", null, null, 1, new RunStarter("human")));
        Assert.Throws<ArgumentException>(() => runs.StartAudit([new("m1", "a", "b")], "claude-code", null, null, 20, new RunStarter("human")));
    }

    static void WriteAuditRun(DuelSettings settings, string id, string status, params (string Match, string Phase)[] games)
    {
        Directory.CreateDirectory(settings.PlaytestRunsFolder);
        // As the server writes it (PlaytestRuns.StartAudit) and the runner keeps it.
        var state = new
        {
            id, pid = int.MaxValue - 7, kind = "audit", duel = "http://localhost:5385", root = settings.PlaytestsFolder, startedBy = new { kind = "human" },
            settings = new { games = games.Length, parallel = 1, auditor = "claude-code", auditorModel = "haiku", auditorEffort = "low", resume = false },
            status, startedUtc = "2026-12-20T10:00:00Z", updatedUtc = "2026-12-20T10:05:00Z",
            games = games.Select((x, i) => new { number = i + 1, match = x.Match, mine = "lib/a", theirs = "lib/b", phase = x.Phase, reports = 0 }).ToList(),
            events = Array.Empty<object>(),
        };
        File.WriteAllText(Path.Combine(settings.PlaytestRunsFolder, id + ".json"), JsonSerializer.Serialize(state));
    }
}
