using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ConsoleUtility;

/// <summary>
/// The control for a paired arena (<c>arena … against=</c>): the same games (seed, decks, seats) played by a baseline
/// agent in A's place, game by game, so a change shows as the games whose outcome it changed rather than as a score
/// within the noise of 600 games. <c>against=</c> takes a control's output (<c>control.txt</c>) or the baseline's agent
/// spec (<c>search</c>): a spec's run is looked up in a cache of controls (%LocalAppData%\MTGBotWorker\controls) keyed
/// by this build, the rules, the decks and every setting that changes the games, and played (and kept) only when it's
/// missing. A build that changes how the baseline plays gets a new key, so a stale control is never used.
/// </summary>
static class PairedControl
{
    static readonly string[] _notGames = ["a", "why", "against", "stop", "workers", "parallel", "verbose", "games"];

    /// <summary>Each game's points for A in the control (1 won, ½ drew, 0 lost), by game index; null where it wasn't played.</summary>
    public static double?[] Load(string rulesPath, string against, IEnumerable<string> settings, int games)
    {
        var path = File.Exists(against) ? against : Cached(rulesPath, against, settings.ToList());
        var points = new double?[games];
        foreach (Match m in Regex.Matches(File.ReadAllText(path), @"pair +(\d+) \(.*\):  A first (\w+) on turn \d+  A second (\w+)"))
        {
            var p = int.Parse(m.Groups[1].Value) - 1;
            if (2 * p + 1 < games)
                (points[2 * p], points[2 * p + 1]) = (Points(m.Groups[2].Value), Points(m.Groups[3].Value));
        }
        return points;
    }

    public static double? Points(string outcome) => outcome switch { "won" => 1, "drew" => 0.5, "lost" => 0, _ => null };

    /// <summary>The cached control for the baseline <paramref name="spec"/>, played first if it isn't there.</summary>
    static string Cached(string rulesPath, string spec, List<string> settings)
    {
        var kept = settings.Where(x => !_notGames.Contains(x.Split('=', 2)[0])).Append($"a={spec}").Order(StringComparer.Ordinal).ToList();
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MTGBotWorker", "controls");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, Key(rulesPath, kept) + ".txt");
        if (File.Exists(path))
        {
            Console.WriteLine($"Control: {path} (cached).");
            return path;
        }
        Console.WriteLine($"Control: playing a={spec} first ({path}).");
        var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add("arena");
        start.ArgumentList.Add(rulesPath);
        foreach (var setting in kept)
            start.ArgumentList.Add(setting);
        foreach (var setting in settings.Where(x => x.Split('=', 2)[0] is "workers" or "parallel"))
            start.ArgumentList.Add(setting);
        start.ArgumentList.Add($"why=Control (kept for reuse): a={spec} on the same games, for paired comparisons on this build.");
        using var arena = Process.Start(start)!;
        var output = arena.StandardOutput.ReadToEnd();
        arena.WaitForExit();
        if (arena.ExitCode != 0 || !output.Contains("  Score "))
            throw new InvalidOperationException($"the control run failed (exit code {arena.ExitCode})");
        File.WriteAllText(path + ".part", output);
        File.Move(path + ".part", path, overwrite: true);
        return path;
    }

    /// <summary>This build (every file beside the program), the rules, the decks folder and the settings that change the games.</summary>
    static string Key(string rulesPath, List<string> kept)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string path)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(Path.GetFileName(path) + "\n"));
            using var file = File.OpenRead(path);
            sha.AppendData(SHA256.HashData(file));
        }
        foreach (var path in Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll").Order(StringComparer.Ordinal))
            Add(path);
        Add(rulesPath);
        if (Directory.Exists("decks"))
            foreach (var path in Directory.EnumerateFiles("decks", "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                Add(path);
        foreach (var setting in kept)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(setting + "\n"));
            // An eval= file counts by its content, not its name.
            foreach (var eval in setting.Split(',').Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && x[0].EndsWith("eval") && File.Exists(x[1])))
                Add(eval[1]);
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset())[..24];
    }

    /// <summary>The games whose outcome differs from the control's: (better for A, worse for A), over the games both played.</summary>
    public static (int Better, int Worse) Compare(double?[] control, IReadOnlyList<string> outcomes)
    {
        var (better, worse) = (0, 0);
        for (var g = 0; g < control.Length && g < outcomes.Count; g++)
            if (control[g] is { } before && outcomes[g] is { } outcome && Points(outcome) is { } after && after != before)
            {
                if (after > before)
                    better++;
                else
                    worse++;
            }
        return (better, worse);
    }

    /// <summary>Two-sided sign test with continuity correction (normal approximation): z, and p.</summary>
    public static (double Z, double P) SignTest(int better, int worse)
    {
        var n = better + worse;
        if (n == 0)
            return (0, 1);
        var z = Math.Max(0, Math.Abs(better - n / 2.0) - 0.5) / Math.Sqrt(n / 4.0);
        return (z, Erfc(z / Math.Sqrt(2)));
    }

    /// <summary>The complementary error function (Numerical Recipes' erfcc, relative error under 1.2e-7).</summary>
    static double Erfc(double x)
    {
        var z = Math.Abs(x);
        var t = 1 / (1 + 0.5 * z);
        var r = t * Math.Exp(-z * z - 1.26551223 + t * (1.00002368 + t * (0.37409196 + t * (0.09678418 + t * (-0.18628806 + t * (0.27886807
            + t * (-1.13520398 + t * (1.48851587 + t * (-0.82215223 + t * 0.17087277)))))))));
        return x >= 0 ? r : 2 - r;
    }
}
