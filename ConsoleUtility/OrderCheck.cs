using System.Collections.Concurrent;
using System.Diagnostics;
using Glyphotype.GlyphAnalysisDTOs.SpanAnalysis;
using Glyphotype.Interfaces;
using Glyphotype.Tokenizers;
using MTGRulesIR.Model;
using MTGRulesIR.Lowering;

namespace ConsoleUtility;

/// <summary>
/// <c>ordercheck [every] [out-file]</c>: whether the names of glyphs decide what any card means. Where two glyphs of one place fit the same text
/// and no <see cref="Glyphotype.Attributes.YieldsToAttribute"/> says which reads it (<see cref="TieFinder"/>), the lines are read and lowered
/// again with the other of the two. A pair by which any line comes to mean something else is a finding, and the exit code is then 1: one of
/// the two needs a mark. Each finding is printed with its lines; with an out-file, also written there as tab-separated
/// <c>taken, other, card, line</c>. The line overrides are left out, as they would hide what the grammar makes of their lines.
/// </summary>
static class OrderCheck
{
    public static int Run(IDocumentRepository repository, int every, string outFile)
    {
        var grammar = GlyphGrammar.Default;
        var finder = new TieFinder(grammar);
        var lowering = new CorpusLowering(overrides: LineOverrides.Empty);
        var documents = Lower.Read(repository, every).SelectMany(x => new[] { x.Front, x.Back, x.Cleaved }).Where(x => x is not null).ToList();

        var started = Stopwatch.StartNew();
        var tied = new ConcurrentDictionary<Tie, ConcurrentBag<ProcessedDocument>>();

        documents.AsParallel().ForAll(document =>
        {
            foreach (var tie in document.Lines.SelectMany(finder.Find).Distinct())
                tied.GetOrAdd(tie, _ => []).Add(document);
        });

        var tiedDocuments = tied.Values.SelectMany(x => x).Distinct().ToList();
        Console.WriteLine($"{tied.Count:N0} pairs of glyphs tie, in {tiedDocuments.Count:N0} documents, {tied.Values.Sum(x => x.Count):N0} times ({started.Elapsed.TotalSeconds:F1}s)");
        started.Restart();

        string[] Meanings(ProcessedDocument document) => lowering.Lower(document).Lines.Select(x => IrJson.Serialize(x)).ToArray();
        var today = tiedDocuments.AsParallel().Select(x => (Document: x, Meanings: Meanings(x))).ToDictionary(x => x.Document, x => x.Meanings);
        Console.WriteLine($"Lowered as read today ({started.Elapsed.TotalSeconds:F1}s)");
        started.Restart();

        var findings = tied
            .SelectMany(x => finder.Otherwise(x.Key) is var otherwise ? x.Value.Select(document => (Tie: x.Key, Grammar: otherwise, Document: document)) : [])
            .AsParallel()
            .SelectMany(x =>
            {
                var before = today[x.Document];
                var after = Meanings(TieFinder.Reread(x.Document, x.Grammar, x.Tie));
                return Enumerable.Range(0, before.Length).Where(i => i >= after.Length || before[i] != after[i])
                    .Select(i => (x.Tie, Card: x.Document.Document.Name, Line: x.Document.Lines[i].SourceText.FormattedText));
            })
            .Distinct().ToList()
            .GroupBy(x => x.Tie).OrderByDescending(x => x.Count()).ThenBy(x => x.Key.Taken.Name, StringComparer.Ordinal).ThenBy(x => x.Key.Other.Name, StringComparer.Ordinal).ToList();

        foreach (var finding in findings)
        {
            Console.WriteLine($"{finding.Key.Taken.Name} reads what {finding.Key.Other.Name} would read differently, and only their names say so: {finding.Count():N0} lines. {finding.Key.Other.Name} needs [YieldsTo(typeof({finding.Key.Taken.Name}))], or the other way around.");

            foreach (var (_, card, line) in finding.OrderBy(x => x.Line.Length).ThenBy(x => x.Card, StringComparer.Ordinal).Take(3))
                Console.WriteLine($"    {card}: {line}");
        }

        if (outFile is not null)
            File.WriteAllLines(outFile, findings.SelectMany(x => x.Select(y => $"{x.Key.Taken.Name}\t{x.Key.Other.Name}\t{y.Card}\t{y.Line}").Order(StringComparer.Ordinal)));

        Console.WriteLine($"{findings.Count:N0} pairs need a mark ({started.Elapsed.TotalSeconds:F1}s)");
        return findings.Count == 0 ? 0 : 1;
    }
}
