using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MTGDuel.Server.Assistant;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;

namespace MTGDuel.Server.Audit;

/// <summary>One thing the auditor thinks went wrong, as it answers.</summary>
public sealed record AuditFinding(string Title, string Category, int Turn, string Expected, string Observed, string Evidence, string Confidence);

/// <summary>
/// Reads saved games for bugs with no one watching: each game is played again and told as a <see cref="GameDigest"/>,
/// a local agent (the Claude Code CLI, reading the digest and the source, writing nothing) checks every resolution
/// against its card's text and the bot's play against basic strategy, and what it finds is filed as bug reports
/// marked <c>"source": "ai-audit"</c>, beside the players' own. A game audited once is skipped after (audit.json).
/// </summary>
public sealed partial class GameAuditor(DuelSettings settings, DeckCatalog decks, CardCatalog cards, LocalAgent agent, string sourceRoot, string model, string effort, Action<string> say)
{
    public const string Source = "ai-audit";

    public string Folder => Path.Combine(Path.GetDirectoryName(settings.ReportsFolder.TrimEnd('\\', '/'))!, "audit");

    public async Task<int> Audit(IReadOnlyList<string> logs, bool force, bool digestOnly, CancellationToken cancel)
    {
        Directory.CreateDirectory(Folder);
        var indexPath = Path.Combine(Folder, "audit.json");
        var index = File.Exists(indexPath) ? JsonNode.Parse(File.ReadAllText(indexPath))!.AsObject() : new JsonObject();
        var filed = 0;
        foreach (var log in logs)
        {
            var name = Path.GetFileName(log);
            if (!force && !digestOnly && index[name] is not null)
            {
                say($"{name}: audited before, skipped (--force to audit again)");
                continue;
            }
            DigestResult digest;
            try
            {
                digest = GameDigest.Build(log, decks, cards);
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException)
            {
                say($"{name}: can't be read ({ex.Message})");
                continue;
            }
            var digestPath = Path.Combine(Folder, Path.ChangeExtension(name, ".digest.txt"));
            await File.WriteAllTextAsync(digestPath, digest.Text, new UTF8Encoding(false), cancel);
            say($"{name}: {digest.Turns} turns, {digest.Replayed}/{digest.Decisions} decisions replayed{(digest.Diverged is null ? "" : " (diverged)")}, digest {digest.Text.Length / 1024} KB");
            if (digestOnly || digest.Replayed == 0)
                continue;

            var started = DateTime.UtcNow;
            var (findings, cost, error) = await Ask(digestPath, cancel);
            if (error is not null)
            {
                say($"{name}: the agent failed: {error}");
                continue;
            }
            foreach (var finding in findings)
            {
                FileReport(finding, digest, log);
                filed++;
                say($"  [{finding.Category}, turn {finding.Turn}, {finding.Confidence}] {finding.Title}");
            }
            index[name] = new JsonObject { ["auditedUtc"] = started, ["model"] = model, ["findings"] = findings.Count, ["costUsd"] = Math.Round(cost, 2), ["replayed"] = digest.Replayed, ["decisions"] = digest.Decisions };
            await File.WriteAllTextAsync(indexPath, index.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), cancel);
            say($"{name}: {findings.Count} finding(s), ${cost:F2}, {(DateTime.UtcNow - started).TotalMinutes:F1} min");
        }
        return filed;
    }

    async Task<(List<AuditFinding> Findings, double Cost, string Error)> Ask(string digestPath, CancellationToken cancel)
    {
        var status = await agent.GetStatusAsync();
        if (!status.IsAvailable)
            return ([], 0, status.Reason);
        // What's been reported already, so the auditor doesn't file it again.
        var known = Path.Combine(Folder, "known-reports.txt");
        await File.WriteAllLinesAsync(known, BugReports.List(settings.ReportsFolder).Select(x => $"[{x.Status}] [{x.Category}] {x.Title} — {x.Description?.ReplaceLineEndings(" ")}"), cancel);
        var prompt = Path.Combine(Folder, "auditor-prompt.md");
        await File.WriteAllTextAsync(prompt, AuditPrompt.System(sourceRoot), cancel);
        List<string> arguments =
        [
            "--system-prompt-file", prompt,
            "--tools", "Read,Grep,Glob",
            "--allowedTools", "Read Grep Glob",
            "--permission-mode", "dontAsk",
            "--setting-sources", "",
            "--disable-slash-commands",
            "--add-dir", Folder,
        ];
        if (sourceRoot is not null)
            arguments.AddRange(["--add-dir", sourceRoot]);
        var session = agent.CreateSession(Folder, arguments, model, effort);
        var reply = new StringBuilder();
        double cost = 0;
        string error = null;
        await foreach (var e in session.SendAsync(AuditPrompt.Task(digestPath, known), cancel))
            switch (e)
            {
                case AgentText t:
                    if (t.StartsMessage)
                        reply.Clear();
                    reply.Append(t.Text);
                    break;
                case AgentTurnCompleted done:
                    cost += done.CostUsd;
                    break;
                case AgentTurnFailed failed:
                    error = failed.Message;
                    break;
            }
        if (error is not null)
            return ([], cost, error);
        var text = reply.ToString();
        var json = FindingsBlock().Match(text);
        if (!json.Success)
            return ([], cost, "no findings block in the reply: " + text[..Math.Min(text.Length, 400)]);
        try
        {
            var findings = JsonSerializer.Deserialize<List<AuditFinding>>(json.Groups[1].Value, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
            return (findings.Where(x => !string.IsNullOrWhiteSpace(x.Title)).ToList(), cost, null);
        }
        catch (JsonException ex)
        {
            return ([], cost, "findings aren't valid JSON: " + ex.Message);
        }
    }

    void FileReport(AuditFinding finding, DigestResult digest, string log)
    {
        var header = digest.Header;
        var category = BugReportKinds.Parse(finding.Category) ?? BugReportKinds.Engine;
        var description = new StringBuilder();
        description.AppendLine($"Expected: {finding.Expected}");
        description.AppendLine($"Observed: {finding.Observed}");
        if (!string.IsNullOrWhiteSpace(finding.Evidence))
            description.AppendLine($"Evidence: {finding.Evidence}");
        description.Append($"(Filed by the game auditor, {model}; confidence {finding.Confidence ?? "?"}. Game {Path.GetFileName(log)}, digest {Path.ChangeExtension(Path.GetFileName(log), ".digest.txt")} in {Folder}.)");
        var report = new JsonObject
        {
            ["title"] = finding.Title,
            ["description"] = description.ToString(),
            ["category"] = category,
            ["status"] = BugReports.Open,
            ["source"] = Source,
            ["confidence"] = finding.Confidence,
            ["model"] = model,
            ["createdUtc"] = DateTime.UtcNow,
            ["header"] = JsonSerializer.SerializeToNode(header, EventJson.Options),
            ["position"] = new JsonObject { ["matchId"] = header.MatchId, ["gameNumber"] = header.GameNumber, ["turn"] = finding.Turn },
            ["log"] = Path.GetFileName(log),
        };
        BugReports.Write(settings.ReportsFolder, report, header.MatchId, header.GameNumber, finding.Turn, log);
    }

    [GeneratedRegex(@"```json\s*(\[[\s\S]*?\])\s*```")]
    private static partial Regex FindingsBlock();
}
