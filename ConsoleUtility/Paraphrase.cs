using MTGGlyphs.Data;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// <c>paraphrase in.tsv out.jsonl</c>: line overrides written as paraphrases. Each row of <c>in.tsv</c> is a card (or face)
/// name, its types ("Artifact,Creature"), a line's text exactly as the corpus has it, the same line reworded in phrasing the
/// grammar already reads ({this} for the card), and a note. The paraphrases are lowered with the grammar built once; each
/// that lowers fully and engine-closed becomes a <see cref="LineOverride"/> for the original text, with the paraphrase's
/// abilities (reminder text's left out). The rest are printed with what stayed opaque or open, to reword again.
/// </summary>
static class Paraphrase
{
    public static void Run(string inPath, string outPath)
    {
        var rows = File.ReadLines(inPath).Where(x => !string.IsNullOrWhiteSpace(x) && !x.StartsWith("//", StringComparison.Ordinal))
            .Select(x => x.Split('\t')).ToList();
        var grammar = GlyphGrammar.Default;
        var lowering = new CorpusLowering();
        var written = 0;
        // A row may be one of several wordings of a line, tried in order: the first that lowers is kept.
        var done = new HashSet<(string, string)>();
        using var writer = new StreamWriter(outPath);
        foreach (var row in rows)
        {
            if (row.Length < 4)
            {
                Console.WriteLine($"SKIP (needs card, types, text, paraphrase[, note]): {string.Join(" | ", row)}");
                continue;
            }
            var (name, types, text, paraphrase, note) = (row[0], row[1], row[2], row[3], row.ElementAtOrDefault(4));
            if (done.Contains((name, text)))
                continue;
            var document = new ProcessedDocument(new Card { Name = name, Text = paraphrase, Types = types }, grammar);
            var rules = lowering.Lower(document);
            var problems = rules.Lines.SelectMany(x => x.Opaque.Concat(x.Open ?? [])).ToList();
            if (problems.Count > 0 || rules.Lines.Count == 0)
            {
                Console.WriteLine($"FAIL {name} | {paraphrase} | {(problems.Count > 0 ? string.Join(", ", problems) : "nothing lowered")}");
                continue;
            }
            var abilities = rules.Lines.SelectMany(line => line.Abilities.Where((_, i) => !(line.Reminders?.Contains(i) ?? false))).ToList();
            done.Add((name, text));
            writer.WriteLine(IrJson.Serialize(new LineOverride(name, text, abilities, string.IsNullOrWhiteSpace(note) ? $"As \"{paraphrase}\"." : note)));
            written++;
        }
        Console.WriteLine($"{written} of {rows.Select(x => (x[0], x.ElementAtOrDefault(2))).Distinct().Count()} lines written to {outPath}");
    }
}
