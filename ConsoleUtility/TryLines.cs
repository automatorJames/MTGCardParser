using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// <c>trylines rules.jsonl overrides.jsonl[,more.jsonl] [out.jsonl]</c>: hand-written line overrides tried on an already lowered corpus,
/// in seconds where a <c>lower</c> takes minutes. Prints the overrides no line matches, the slots left opaque or open, and what the
/// interpreter can't execute; <c>out.jsonl</c> gets the touched cards with the overrides in place, as <c>lower</c> would write them.
/// A draft's check: the corpus is still lowered with the override files before they are committed.
/// </summary>
static class TryLines
{
    public static void Run(string rulesPath, string overridePaths, string outPath)
    {
        var overrides = overridePaths.Split(',').SelectMany(File.ReadLines).Where(x => x.StartsWith('{')).Select(IrJson.Deserialize<LineOverride>)
            .GroupBy(x => x.Card.ToLowerInvariant()).ToDictionary(x => x.Key, x => x.ToList());
        // A card is read only where its line names one of the overrides' cards, front or back.
        var names = overrides.Keys.ToHashSet();
        var used = new HashSet<LineOverride>(ReferenceEqualityComparer.Instance);
        List<string> written = [];
        var (freed, lines) = (0, 0);
        foreach (var card in File.ReadLines(rulesPath).AsParallel().AsOrdered().Where(x => !string.IsNullOrWhiteSpace(x)).Select(IrJson.Deserialize<CardRules>)
            .Where(x => x.Faces.Any(f => names.Contains(f.Name.ToLowerInvariant()))))
        {
            CardRules Applied(CardRules face) => face is null || !overrides.TryGetValue(face.Name.ToLowerInvariant(), out var own) ? face
                : face with
                {
                    Lines = face.Lines.Select(line =>
                    {
                        if (own.LastOrDefault(x => Normalize(x.Text) == Normalize(line.Text)) is not { } found)
                            return line;
                        used.Add(found);
                        lines++;
                        var tried = CorpusLowering.Overridden(line, found);
                        if (!tried.EngineClosed)
                            Console.WriteLine($"NOT CLOSED {face.Name} | {string.Join(", ", tried.Opaque.Concat(tried.Open ?? []))} | {line.Text}");
                        return tried;
                    }).ToList()
                };
            var patched = Applied(card) with { Back = Applied(card.Back) };
            written.Add(IrJson.Serialize(patched));
            if (patched.EngineClosed && InterpretReport.BlockersOf(patched) is { Count: > 0 } blockers)
                Console.WriteLine($"BLOCKED {card.Name} | {string.Join(", ", blockers)}");
            else if (patched.EngineClosed)
                freed++;
            else
                Console.WriteLine($"STILL OPEN {card.Name} | {string.Join(" / ", patched.AllLines.Where(x => !x.EngineClosed).Select(x => x.Text[..Math.Min(80, x.Text.Length)]))}");
        }
        foreach (var unused in overrides.Values.SelectMany(x => x).Where(x => !used.Contains(x)))
            Console.WriteLine($"NO SUCH LINE {unused.Card} | {unused.Text}");
        if (outPath is not null)
            File.WriteAllLines(outPath, written);
        Console.WriteLine($"{lines} lines on {written.Count} cards tried, {freed} cards executable");
    }

    static string Normalize(string text) =>
        string.Join(' ', (text ?? "").Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
