using MTGEngine.Core;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// <c>interpret rules.jsonl [out-dir]</c>: reads a lowered corpus and reports what of it the engine's interpreter can
/// execute - lines and cards whose every node the engine handles - and the node kinds that most often stand in the
/// way (see <see cref="InterpretReport"/>). Written as <c>interpret-report.txt</c> next to the input unless a directory is given.
/// </summary>
static class Interpret
{
    public static void Run(string rulesPath, string outDir)
    {
        var report = new InterpretReport();
        foreach (var line in File.ReadLines(rulesPath))
            if (!string.IsNullOrWhiteSpace(line))
                report.Add(IrJson.Deserialize<CardRules>(line));

        var text = report.ToText();
        var dir = outDir ?? Path.GetDirectoryName(Path.GetFullPath(rulesPath)) ?? ".";
        File.WriteAllText(Path.Combine(dir, "interpret-report.txt"), text);
        // Every non-executable card with all its blockers, tab-separated, for tools/blocker_clusters.py.
        File.WriteAllLines(Path.Combine(dir, "blockers.txt"), report.Blocked.Select(x => string.Join('\t', [x.Card, .. x.Blockers])));
        Console.WriteLine(text);
    }

    /// <summary>
    /// <c>blocked-by rules.jsonl kind</c>: the cards whose only blocker is the node kind named as the interpret report names
    /// it ("Term[StackAbilityKind]", "AdditionalPhase"), each with the line text it blocks: the work list for one engine item.
    /// </summary>
    public static void ListBlockedBy(string rulesPath, string kind)
    {
        var report = new InterpretReport { Listing = kind };
        foreach (var line in File.ReadLines(rulesPath))
            if (!string.IsNullOrWhiteSpace(line))
                report.Add(IrJson.Deserialize<CardRules>(line));
        foreach (var (card, text) in report.Listed)
            Console.WriteLine($"{card} | {text}");
        Console.WriteLine($"{report.Listed.Select(x => x.Card).Distinct().Count()} cards, {report.Listed.Count} lines blocked only by {kind}");
    }
}
