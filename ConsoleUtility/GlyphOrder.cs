using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Glyphotype.Attributes;
using Glyphotype.GlyphPrimitives;
using Glyphotype.Interfaces;
using Glyphotype.RegexGeneration.Graph;
using Glyphotype.RegexGeneration.Graph.Nodes;
using Glyphotype.Tokenizers;
using MTGRulesIR.Lowering;

namespace ConsoleUtility;

/// <summary>
/// <c>glyphorder out-dir [every] [policy ...]</c>: what it would mean to take the glyph that accounts for the most of a text itself, rather
/// than the first that fits (GLYPH-ORDER-TODO.md). It changes nothing: today's readings are walked, and at every place in one - a clause of
/// a line, or what fills an open slot - each glyph that fits is scored.
/// <list type="bullet">
/// <item><c>report.txt</c>: under each policy, how many lines have a place where the best score isn't today's glyph, and the pairs of glyphs, by lines.</item>
/// <item><c>places.jsonl</c>: every distinct place with two fits or more, with each fit's words by kind, to try other weights on.</item>
/// <item><c>differences.jsonl</c>: each line's outermost differences.</item>
/// <item><c>conflicts.tsv</c>: each line's places where two glyphs fit and only a pattern's length or a type's name says which reads it.</item>
/// </list>
/// With policies named ("first" is today's order), the corpus is also read again by each and lowered, with the line overrides and without
/// them, into <c>out-dir/policy</c>, to compare what the cards come to mean. <c>cost</c> instead times the reading alone, on one thread and on all.
/// </summary>
static class GlyphOrder
{
    /// <summary>What a word counts, by who accounts for it: the glyph's own literal text (that of the glyphs nested in it included), or a vocabulary, number or pattern. A word in an open slot counts as much of that as the filler accounts for, times <see cref="InSlot"/>.</summary>
    const double Literal = 1, Typed = 0.6, InSlot = 0.3;

    /// <summary>Scores nearer than this are a tie, which today's order settles.</summary>
    const double Near = 0.05;

    static readonly Dictionary<string, Func<Type, int>> _policies = new()
    {
        // Every number kept as it is: the score only takes the place of the pattern's length, among the unmarked.
        ["marks"] = ByMarks,
        // Only the last resorts are kept apart: the clauses held as literals, and the glyphs from -100 down.
        ["fallbacks"] = type => TokenizationOrderAttribute.IsLastResort(type) ? 3 : type.IsDefined(typeof(DependentAttribute)) ? 2 : Order(type) <= -9 ? 1 : 0,
        // Everything against everything.
        ["none"] = _ => 0,
        // Not a score: today's order, but by the patterns' true lengths, which the order's own count has wrapped around for the longest.
        ["length"] = ByMarks,
        // Nor this: the runner-up of today's order wherever only length or name puts it second, to see where that is all that keeps the meaning.
        ["second"] = ByMarks,
    };

    static int ByMarks(Type type) => type.IsDefined(typeof(DependentAttribute)) ? 1_000_000 + (Order(type) ?? 0) : Order(type) ?? 1_000;

    static readonly ConcurrentDictionary<Type, int?> _orders = new();

    static int? Order(Type type) => _orders.GetOrAdd(type, x => x.GetCustomAttribute<TokenizationOrderAttribute>()?.Order);

    /// <summary>One glyph that fits a place, and how many of the words are literal or typed, its own or in a slot of it.</summary>
    sealed record Scored(Type Type, int Length, int Literal, int Typed, int SlotLiteral, int SlotTyped)
    {
        public double Score => GlyphOrder.Literal * Literal + GlyphOrder.Typed * Typed + InSlot * (GlyphOrder.Literal * SlotLiteral + GlyphOrder.Typed * SlotTyped);

        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Type.Name} {Score:0.0} ({Literal}/{Typed}/{SlotLiteral}/{SlotTyped})");
    }

    sealed class ByScore(string policy) : FitChooser
    {
        readonly ConcurrentDictionary<Type, int> _tiers = new();

        public override int TierOf(Type type) => _tiers.GetOrAdd(type, _policies[policy]);

        public override Fit Choose(IReadOnlyList<Fit> fits)
        {
            if (policy == "second")
                return fits[1];
            if (policy == "length")
                return ByMarks(fits[0].Graph.RootGlyphType) == 1_000 ? fits.MaxBy(x => x.Graph.BuiltRegex.TrueLength) : fits[0];
            return fits[Best([.. fits.Select(ScoreOf)])];
        }
    }

    /// <summary>The first with the best score, or one near it.</summary>
    static int Best(IReadOnlyList<Scored> fits)
    {
        var best = fits.Max(x => x.Score);
        return Enumerable.Range(0, fits.Count).First(i => fits[i].Score > best - Near);
    }

    /// <summary>The fits a policy compares: those of the first tier that has any.</summary>
    static List<Scored> Compared(IReadOnlyList<Scored> fits, string policy)
    {
        var tier = _policies[policy](fits[0].Type);
        return fits.TakeWhile(x => _policies[policy](x.Type) == tier).ToList();
    }

    static Scored ScoreOf(Fit fit)
    {
        var root = fit.Glyph.CaptureContext.RootCaptureTrace;
        var text = root.CaptureValue;
        var (typed, slot) = (new bool[text.Length], new bool[text.Length]);

        void Mark(bool[] on, int index, int length) => Array.Fill(on, true, index - root.Index, length);

        void Walk(CaptureTrace trace)
        {
            foreach (var child in trace.EffectiveChildren)
            {
                if (child.SourceNode is DynamicGlyphNode)
                    Mark(slot, child.Index, child.Length);
                else if (child.SourceNode is EnumNode or PrimitiveNode)
                    Mark(typed, child.Index, child.Length);
                Walk(child);
            }
        }

        foreach (var pattern in fit.Glyph.CaptureContext.PatternCaptures ?? [])
            Mark(typed, pattern.Index, pattern.Length);
        Walk(root);

        var counts = new int[4];
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ')
                continue;
            var start = i;
            var (typedChars, slotChars, chars) = (0, 0, 0);
            for (; i < text.Length && text[i] != ' '; i++)
            {
                // A comma or a quote goes with its word, and doesn't say whose the word is.
                if (text[i] is ',' or '.' or '"' or ':' or ';' or '(' or ')')
                    continue;
                chars++;
                typedChars += typed[i] ? 1 : 0;
                slotChars += slot[i] ? 1 : 0;
            }
            if (chars > 0)
                counts[(slotChars * 2 > chars ? 2 : 0) + (typedChars * 2 > chars ? 1 : 0)]++;
        }

        return new(root.RootNode.Navigation.NodeType, text.Length, counts[0], counts[1], counts[2], counts[3]);
    }

    static int LengthOf(Type type) => GlyphTypeCache.GetRegexGraph(type).BuiltRegex.MinifiedRegexLength;

    static long TrueLengthOf(Type type) => GlyphTypeCache.GetRegexGraph(type).BuiltRegex.TrueLength;

    sealed record Difference(string Policy, string Card, string Line, string Text, bool InSlot, Scored Today, Scored Best);

    public static void Run(IDocumentRepository repository, string outDir, int every, string[] policies)
    {
        Directory.CreateDirectory(outDir);
        var grammar = GlyphGrammar.Default;

        if (policies is ["cost", ..])
        {
            Cost(repository, grammar, every);
            return;
        }

        if (policies.Length == 0 || policies.Contains("report"))
            Report(Lower.Read(repository, every), grammar, outDir);

        foreach (var policy in policies.Where(x => x != "report"))
        {
            grammar.ChooseBy(policy == "first" ? null : new ByScore(policy));
            var documents = Lower.Read(repository, every);
            Lower.Write(documents, LineOverrides.Default, Path.Combine(outDir, policy, "with"));
            Lower.Write(documents, LineOverrides.Empty, Path.Combine(outDir, policy, "own"));
        }

        grammar.ChooseBy(null);
    }

    static void Report(List<(ProcessedDocument Front, ProcessedDocument Back, ProcessedDocument Cleaved, bool Melds)> documents, GlyphGrammar grammar, string outDir)
    {
        var tokenizer = grammar.Tokenizer;
        var places = new ConcurrentDictionary<(string Text, int Index, Type Scope, bool Dependents), (List<Scored> Fits, int[] Uses)>();
        var policies = _policies.Keys.Where(x => x is not ("length" or "second")).ToArray();
        var conflicts = new ConcurrentDictionary<(string Card, string Line, string Decided, string Today, string Second), byte>();
        var differences = new ConcurrentBag<Difference>();
        var (lines, placesSeen, mismatched) = (0, 0, 0);
        var several = policies.ToDictionary(x => x, _ => 0);
        var tiedLines = policies.ToDictionary(x => x, _ => new ConcurrentDictionary<(string, string, string), int>());
        var decided = policies.ToDictionary(x => x, _ => new ConcurrentDictionary<(string, string), byte>());

        List<Scored> FitsAt(string text, int index, Type scope, bool dependents)
        {
            var (fits, uses) = places.GetOrAdd((text, index, scope, dependents), x => (tokenizer.FitsAt(x.Text, x.Index, x.Scope, x.Dependents).Select(ScoreOf).ToList(), new int[1]));
            Interlocked.Increment(ref uses[0]);
            return fits;
        }

        void Line(string card, ProcessedLine line)
        {
            var text = line.SourceText.FormattedText;
            Interlocked.Increment(ref lines);
            var several_ = new HashSet<string>();

            // The policies still agreeing with today's reading above this place: below a difference, what is read is another thing altogether.
            HashSet<string> Place(string at, int index, Type scope, bool dependents, Type today, bool inSlot, HashSet<string> agreeing)
            {
                Interlocked.Increment(ref placesSeen);
                var fits = FitsAt(at, index, scope, dependents);
                if (fits.Count == 0 || fits[0].Type != today)
                {
                    Interlocked.Increment(ref mismatched);
                    return agreeing;
                }
                if (fits.Count == 1)
                    return agreeing;
                var still = new HashSet<string>(agreeing);
                foreach (var policy in agreeing)
                {
                    var compared = Compared(fits, policy);
                    if (compared.Count > 1)
                        several_.Add(policy);
                    if (policy == "marks" && compared.Count > 1)
                        conflicts.TryAdd((card, text, Order(today) is { } order ? $"name, both {order}" : today.IsDefined(typeof(DependentAttribute)) ? "name, both dependent" : "length", today.Name, compared[1].Type.Name), 0);
                    var best = Best(compared);
                    foreach (var other in compared.Skip(1))
                        decided[policy].TryAdd((today.Name, other.Type.Name), 0);
                    if (best != 0)
                    {
                        still.Remove(policy);
                        differences.Add(new(policy, card, text, at[index..], inSlot, fits[0], compared[best]));
                    }
                    else if (compared.Skip(1).FirstOrDefault(x => x.Score > compared[0].Score - Near) is { } tied)
                        tiedLines[policy].TryAdd((today.Name, tied.Type.Name, card + "\t" + text), 0);
                }
                return still;
            }

            void Slots(CaptureTrace trace, HashSet<string> agreeing)
            {
                foreach (var child in trace.EffectiveChildren)
                {
                    var below = agreeing;
                    if (child.SourceNode is DynamicGlyphNode { Navigation: var navigation } && child.ClrValue is DynamicGlyph { ResolvedType: { } type })
                        below = Place(child.CaptureValue, 0, navigation.Prop?.GetCustomAttribute<TypeFilterAttribute>()?.Type ?? typeof(Glyph),
                            !TokenizationOrderAttribute.IsLastResort(navigation.Prop?.DeclaringType), type, true, agreeing);
                    if (below.Count > 0)
                        Slots(child, below);
                }
            }

            foreach (var root in line.MatchedCaptureTraceRoots)
                Slots(root, Place(root.CaptureContext.SourceText, root.Index, typeof(Glyph), false, root.RootNode.Navigation.NodeType, false, [.. policies]));

            lock (several)
                foreach (var policy in several_)
                    several[policy]++;
        }

        var started = Stopwatch.StartNew();
        documents.SelectMany(x => new[] { x.Front, x.Back }).Where(x => x is not null).AsParallel()
            .ForAll(document => document.Lines.ForEach(x => Line(document.Document.Name, x)));

        using (var writer = new StreamWriter(Path.Combine(outDir, "report.txt")))
        {
            void Say(string text)
            {
                Console.WriteLine(text);
                writer.WriteLine(text);
            }

            Say($"{lines:N0} lines, {placesSeen:N0} places in their readings ({places.Count:N0} distinct, {places.Values.Count(x => x.Fits.Count > 1):N0} of them with several fits); at {mismatched:N0} the first fit wasn't the reading's own; {started.Elapsed.TotalSeconds:F0}s");
            var unmarked = grammar.TopLevelTypes.Where(x => Order(x) is null).ToList();
            var wrapped = unmarked.Where(x => LengthOf(x) != TrueLengthOf(x)).ToList();
            Say($"{grammar.TopLevelTypes.Count:N0} top-level glyphs, {unmarked.Count:N0} of them unmarked and tried longest pattern first; {wrapped.Count:N0} of those have a pattern too long for the count, which wraps around ({wrapped.Count(x => LengthOf(x) < 0):N0} count as less than nothing); "
                + $"the longest is {unmarked.Max(TrueLengthOf):N0} characters ({unmarked.MaxBy(TrueLengthOf).Name})");
            var truly = unmarked.OrderByDescending(TrueLengthOf).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
            foreach (var type in truly.Take(200))
                writer.WriteLine($"  length {TrueLengthOf(type),18:N0} {(LengthOf(type) == TrueLengthOf(type) ? "" : $"counted as {LengthOf(type):N0}"),-28} {type.Name}, {truly.IndexOf(type) + 1:N0} by length, tried {unmarked.IndexOf(type) + 1:N0}");

            foreach (var policy in policies)
            {
                var own = differences.Where(x => x.Policy == policy).ToList();
                var pairs = own.GroupBy(x => (Today: x.Today.Type.Name, Best: x.Best.Type.Name))
                    .Select(x => (x.Key, Lines: x.Select(y => (y.Card, y.Line)).Distinct().Count(), Example: x.OrderBy(y => y.Line.Length).ThenBy(y => y.Line, StringComparer.Ordinal).First()))
                    .OrderByDescending(x => x.Lines).ThenBy(x => x.Key.Today, StringComparer.Ordinal).ThenBy(x => x.Key.Best, StringComparer.Ordinal).ToList();
                Say($"\n== {policy}: {own.Select(x => (x.Card, x.Line)).Distinct().Count():N0} lines differ, in {pairs.Count:N0} pairs; {several[policy]:N0} lines have a place with several fits compared ({decided[policy].Count:N0} pairs); "
                    + $"{tiedLines[policy].Keys.Select(x => x.Item3).Distinct().Count():N0} lines have a tie today's order settles ({tiedLines[policy].Keys.Select(x => (x.Item1, x.Item2)).Distinct().Count():N0} pairs)");
                foreach (var (key, count, example) in pairs)
                    writer.WriteLine($"{count,6}  {example.Today} -> {example.Best}{(example.Today.Length == example.Best.Length ? "" : "  [other length]")}  | {example.Card}: {example.Text}");
            }
        }

        // Where nothing but a pattern's length or a type's name says which of two glyphs reads a text.
        File.WriteAllLines(Path.Combine(outDir, "conflicts.tsv"), conflicts.Keys.Select(x => $"{x.Decided}\t{x.Today}\t{x.Second}\t{x.Card}\t{x.Line}").Order(StringComparer.Ordinal));

        static object Row(Scored x) => new { x.Type.Name, Order = Order(x.Type), Dependent = x.Type.IsDefined(typeof(DependentAttribute)), Pattern = LengthOf(x.Type), TruePattern = TrueLengthOf(x.Type), x.Length, Words = new[] { x.Literal, x.Typed, x.SlotLiteral, x.SlotTyped } };

        File.WriteAllLines(Path.Combine(outDir, "places.jsonl"), places.Where(x => x.Value.Fits.Count > 1).OrderBy(x => x.Key.Text, StringComparer.Ordinal)
            .Select(x => JsonSerializer.Serialize(new { x.Key.Text, x.Key.Index, Scope = x.Key.Scope.Name, x.Key.Dependents, Uses = x.Value.Uses[0], Fits = x.Value.Fits.Select(Row) })));
        File.WriteAllLines(Path.Combine(outDir, "differences.jsonl"), differences.OrderBy(x => x.Policy).ThenBy(x => x.Card, StringComparer.Ordinal).ThenBy(x => x.Line, StringComparer.Ordinal)
            .Select(x => JsonSerializer.Serialize(new { x.Policy, x.Card, x.Line, x.Text, x.InSlot, Today = Row(x.Today), Best = Row(x.Best) })));
    }

    /// <summary>Times reading the lines by today's order and by each policy, from an empty memory of slots each time, in turns.</summary>
    static void Cost(IDocumentRepository repository, GlyphGrammar grammar, int every)
    {
        var lines = repository.GetDocumentsAsync().GetAwaiter().GetResult().Where((_, i) => i % every == 0)
            .SelectMany(x => x.GetFormattedLines()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        Console.WriteLine($"{lines.Count:N0} lines, {Environment.ProcessorCount} cores");
        string[] runs = ["first", "marks", "fallbacks", "none"];
        grammar.ChooseBy(null);
        lines.AsParallel().ForAll(x => grammar.Tokenize(x)); // warm

        foreach (var parallel in new[] { false, true })
            for (var round = 1; round <= 3; round++)
                foreach (var run in runs)
                {
                    grammar.ChooseBy(run == "first" ? null : new ByScore(run));
                    GC.Collect();
                    var allocated = GC.GetTotalAllocatedBytes(true);
                    var started = Stopwatch.StartNew();
                    if (parallel)
                        lines.AsParallel().ForAll(x => grammar.Tokenize(x));
                    else
                        lines.ForEach(x => grammar.Tokenize(x));
                    Console.WriteLine($"{(parallel ? "all cores" : "one thread"),-10} round {round} {run,-9} {started.Elapsed.TotalSeconds,7:F2}s {(GC.GetTotalAllocatedBytes(true) - allocated) / 1e9,6:F1} GB allocated");
                }

        grammar.ChooseBy(null);
    }
}
