using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ConsoleUtility;

/// <summary>
/// <c>ladder rules.jsonl [file=bot-ladder.json] [a=search] [only=NAME] [workers=1] [decks=premodern] [results=bot-ladder-results.jsonl]</c>:
/// the bot against fixed opponents, one arena per rung, one after another. A rung pins every setting of a past version
/// (its spec), with its own seed and number of deck pairs, so the same rung played on later commits shows whether the
/// bot got stronger: self-play against today's defaults can't, as both sides move. Each arena is this program run again
/// (<c>arena ... why=</c>), so each records itself for ArenaMonitor. Each result is appended as a line of JSON to the
/// results file, with the commit; the end prints each rung's score beside its last one. <c>only=</c> runs the rungs whose
/// names contain it.
/// </summary>
static class LadderCommands
{
    public static void Run(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        var file = options.GetValueOrDefault("file", "bot-ladder.json");
        var resultsPath = options.GetValueOrDefault("results", "bot-ladder-results.jsonl");
        var a = options.GetValueOrDefault("a", "search");
        var only = options.GetValueOrDefault("only");
        var ladder = JsonNode.Parse(File.ReadAllText(file))!["rungs"]!.AsArray();
        var commit = Commit();
        var past = File.Exists(resultsPath)
            ? File.ReadLines(resultsPath).Where(x => x.Trim().Length > 0).Select(x => JsonNode.Parse(x)!.AsObject()).ToList()
            : new List<JsonObject>();
        var done = new List<(string Rung, double Score, double Low, double High, JsonObject Before)>();

        foreach (var rung in ladder.Select(x => x!.AsObject()))
        {
            var name = rung["name"]!.GetValue<string>();
            if (only is not null && !name.Contains(only, StringComparison.OrdinalIgnoreCase))
                continue;
            var (spec, seed, pairs) = (rung["spec"]!.GetValue<string>(), rung["seed"]!.GetValue<int>(), rung["pairs"]!.GetValue<int>());
            var decks = rung["decks"]?.GetValue<string>() ?? options.GetValueOrDefault("decks", "premodern");
            Console.WriteLine($"== {name}: {a} against {spec.Split(',')[0]} (seed {seed}, {pairs * 2} games)");
            var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, UseShellExecute = false };
            foreach (var arg in new[] { "arena", rulesPath, $"a={a}", $"b={spec}", $"decks={decks}", $"pairs={pairs}", $"seed={seed}",
                         $"workers={options.GetValueOrDefault("workers", "1")}", $"why=Ladder: {a} against the fixed rung \"{name}\", to compare with its earlier results." })
                start.ArgumentList.Add(arg);
            var clock = Stopwatch.StartNew();
            using var arena = Process.Start(start)!;
            string scoreLine = null, pairLine = null;
            while (arena.StandardOutput.ReadLine() is { } line)
            {
                if (line.TrimStart().StartsWith("Score "))
                    scoreLine = line;
                else if (line.TrimStart().StartsWith("Deck pairs:"))
                    pairLine = line;
            }
            arena.WaitForExit();
            if (scoreLine is null || Regex.Match(scoreLine, @"Score ([\d.]+)%.*interval ([\d.]+)% to ([\d.]+)%") is not { Success: true } m)
            {
                Console.WriteLine($"   no score (exit code {arena.ExitCode}); skipped");
                continue;
            }
            double Percent(int group) => double.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture) / 100;
            var (score, low, high) = (Percent(1), Percent(2), Percent(3));
            var swept = pairLine is not null && Regex.Match(pairLine, @"A won both (\d+), B won both (\d+)") is { Success: true } p ? $"{p.Groups[1].Value}-{p.Groups[2].Value}" : "";
            var result = new JsonObject
            {
                ["at"] = DateTime.UtcNow,
                ["commit"] = commit,
                ["a"] = a,
                ["rung"] = name,
                ["seed"] = seed,
                ["games"] = pairs * 2,
                ["score"] = Math.Round(score, 4),
                ["low"] = Math.Round(low, 4),
                ["high"] = Math.Round(high, 4),
                ["sweeps"] = swept,
                ["minutes"] = Math.Round(clock.Elapsed.TotalMinutes, 1),
            };
            File.AppendAllText(resultsPath, result.ToJsonString() + Environment.NewLine);
            var before = past.LastOrDefault(x => x["rung"]?.GetValue<string>() == name && x["a"]?.GetValue<string>() == a);
            done.Add((name, score, low, high, before));
            Console.WriteLine($"   {score:P1} (decided 95% {low:P1} to {high:P1}), pairs {swept}, {clock.Elapsed.TotalMinutes:F0} min");
        }

        Console.WriteLine();
        Console.WriteLine($"Ladder for {a} at {commit}:");
        foreach (var (rung, score, low, high, before) in done)
            Console.WriteLine($"  {rung}: {score:P1} ({low:P1} to {high:P1})"
                + (before is null ? ", first result" : $", was {before["score"]!.GetValue<double>():P1} at {before["commit"]} on {before["at"]!.GetValue<DateTime>():yyyy-MM-dd}"));
    }

    static string Commit()
    {
        try
        {
            var start = new ProcessStartInfo("git", "rev-parse --short HEAD") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using var git = Process.Start(start)!;
            var output = git.StandardOutput.ReadToEnd().Trim();
            git.WaitForExit(5000);
            return output.Length > 0 ? output : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
