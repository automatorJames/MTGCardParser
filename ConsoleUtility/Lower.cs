using Glyphotype.Interfaces;
using MTGGlyphs.Data;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// <c>lower out-dir [every]</c>: the corpus (or every Nth document) tokenized and lowered to the rules IR, written as
/// <c>rules.jsonl</c> (one card's <see cref="CardRules"/> per line), <c>report.txt</c> (what stayed opaque, by glyph
/// type, and which untyped slots keep lowered lines from engine closure) and <c>census.txt</c> (the values every
/// string slot took - the vocabularies still to be closed), with the headline numbers printed.
/// <para>
/// <c>lowertext "text" [types]</c>: one line of card text (with <c>{this}</c> for the card's name) lowered and printed
/// as indented JSON, for looking at what a construction becomes.
/// </para>
/// </summary>
static class Lower
{
    public static void Run(IDocumentRepository repository, string outDir, int every) =>
        Write(Read(repository, every), LineOverrides.Default, outDir);

    /// <summary>The corpus (or every Nth document) read by the grammar: each document, its back face, its text without cleave's bracketed words, and whether it melds.</summary>
    public static List<(ProcessedDocument Front, ProcessedDocument Back, ProcessedDocument Cleaved, bool Melds)> Read(IDocumentRepository repository, int every)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        var grammar = GlyphGrammar.Default;
        var all = repository.GetDocumentsAsync().GetAwaiter().GetResult();
        Console.WriteLine($"Grammar and database in {started.Elapsed.TotalSeconds:F1}s");
        started.Restart();
        var corpus = every > 1 ? all.Where((d, i) => i % every == 0).ToList() : all;
        var melded = MeldedFaces(all);
        // A two-faced card's back face is tokenized and lowered as a document of its own, then carried under the front's rules.
        var documents = corpus.AsParallel().AsOrdered()
            .Select(d => (Front: new ProcessedDocument(WithBracketedWords(d as Card) ?? d, grammar), Back: ((d as Card)?.BackFace ?? MeldedFace(d as Card, melded)) is { } back ? new ProcessedDocument(back, grammar) : null,
                // A cleave card is read a second time without its bracketed words.
                Cleaved: WithoutBracketedWords(d as Card) is { } cleaved ? new ProcessedDocument(cleaved, grammar) : null,
                Melds: (d as Card)?.BackFace is null && MeldedFace(d as Card, melded) is not null))
            .ToList();
        Console.WriteLine($"Tokenized {corpus.Count:N0} documents ({documents.Count(x => x.Back is not null):N0} with a back face) in {started.Elapsed.TotalSeconds:F1}s");
        return documents;
    }

    /// <summary>What <see cref="Read"/> read, lowered and written. (Called by reflection from <see cref="LowerStay"/>, on this assembly as built anew.)</summary>
    public static void Write(List<(ProcessedDocument Front, ProcessedDocument Back, ProcessedDocument Cleaved, bool Melds)> documents, LineOverrides overrides, string outDir)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        var lowering = new CorpusLowering(overrides: overrides);
        // A two-faced card the database has the wrong way around (UntwistFaces) has its texts put right as the rules are written.
        var cards = documents.AsParallel().AsOrdered()
            .Select(d => UntwistFaces(AsMeldCard(lowering.Lower(d.Front) with { Back = d.Back is null ? null : lowering.Lower(d.Back), Cleaved = d.Cleaved is null ? null : lowering.Lower(d.Cleaved) }, d.Melds)))
            .Select(card => (Rules: card, Json: IrJson.Serialize(card))).ToList();
        Console.WriteLine($"Lowered {cards.Count:N0} documents in {started.Elapsed.TotalSeconds:F1}s");
        started.Restart();

        Directory.CreateDirectory(outDir);
        var report = new LoweringReport();
        var census = new VocabularyCensus();

        using (var writer = new StreamWriter(Path.Combine(outDir, "rules.jsonl")))
            foreach (var (card, json) in cards)
            {
                report.Add(card);
                census.Add(card);
                writer.WriteLine(json);
            }

        var text = report.ToText();
        File.WriteAllText(Path.Combine(outDir, "report.txt"), text);
        File.WriteAllText(Path.Combine(outDir, "census.txt"), census.ToText());
        Console.WriteLine(text);
        Console.WriteLine($"Reported and written in {started.Elapsed.TotalSeconds:F1}s");
    }

    /// <summary>
    /// A two-faced card whose faces' texts the database has swapped, put right: a front that says "when this land transforms
    /// into" the back's own name is the back's text ("Havengul Laboratory // Havengul Mystery"). The database isn't changed.
    /// </summary>
    static CardRules UntwistFaces(CardRules rules) =>
        rules.Back is { } back && rules.Name?.Split(" // ") is [_, var name]
            && rules.Lines.Any(x => x.Text.Contains($"transforms into {name}", StringComparison.OrdinalIgnoreCase))
            ? rules with { Lines = back.Lines, Back = back with { Lines = rules.Lines } } : rules;

    /// <summary>
    /// Meld: the melded face of a meld pair ("Gisela, the Broken Blade // Brisela, Voice of Nightmares") isn't a printing
    /// under the pair's name but a card of its own (Brisela), shared by both halves, so the database gives the halves no
    /// back face. The one-faced cards by name, to find it among.
    /// </summary>
    static Dictionary<string, Card> MeldedFaces(IEnumerable<IDocument> all) =>
        all.OfType<Card>().Where(x => x.Name is { } name && !name.Contains(" // ")).GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.First());

    /// <summary>A two-faced card with no back face whose back is a card of its own: a meld card's melded face (Brisela, under Gisela and under Bruna).</summary>
    static Card MeldedFace(Card card, Dictionary<string, Card> melded) =>
        card is { BackFace: null, Name: { } name } && name.Split(" // ") is [var front, var back] && front != back && melded.TryGetValue(back, out var face) ? face : null;

    /// <summary>A meld card says so in its keywords (the halves that only say "melds with …" don't in the database), which is how the engine knows its back face is melded into, not transformed to.</summary>
    static CardRules AsMeldCard(CardRules rules, bool melds)
    {
        if (rules.Back is null || !melds)
            return rules;
        var info = rules.Info ?? new CardInfo();
        return (info.Keywords ?? []).Contains("Meld") ? rules : rules with { Info = info with { Keywords = [.. info.Keywords ?? [], "Meld"] } };
    }

    /// <summary>
    /// A card with cleave as it reads cast for its cleave cost: the same card with the words in square brackets (and
    /// the brackets) taken out of its text. Null for any other card.
    /// </summary>
    public static Card WithoutBracketedWords(Card card) => Bracketed(card, @"\s*\[[^\]]*\]", "");

    /// <summary>The same card as it reads cast for its mana cost: the words in square brackets there and only the brackets taken out.</summary>
    static Card WithBracketedWords(Card card) => Bracketed(card, @"[\[\]]", "");

    static Card Bracketed(Card card, string pattern, string with)
    {
        if (card?.Text is not { } text || !text.Contains('[') || !text.Split('\n').Any(x => x.TrimStart().StartsWith("cleave ", StringComparison.OrdinalIgnoreCase)))
            return null;
        var lines = text.Split('\n').Select(line =>
        {
            var kept = System.Text.RegularExpressions.Regex.Replace(line, pattern, with);
            kept = System.Text.RegularExpressions.Regex.Replace(kept, @"[ \t]{2,}", " ");
            return kept.Trim();
        });
        return new Card
        {
            CardId = card.CardId, Name = card.Name, Text = string.Join("\n", lines.Where(x => x.Length > 0)), ManaCost = card.ManaCost, Types = card.Types, Supertypes = card.Supertypes,
            Subtypes = card.Subtypes, Keywords = card.Keywords, Power = card.Power, Toughness = card.Toughness, Loyalty = card.Loyalty, Defense = card.Defense, SetCode = card.SetCode, SetSequence = card.SetSequence, Colors = card.Colors,
        };
    }

    public static void RunText(string text, string types)
    {
        var card = new Card { Name = "Sample", Text = text, Types = types ?? "Creature" };
        var document = new ProcessedDocument(card, GlyphGrammar.Default);
        var rules = new CorpusLowering().Lower(document);
        Console.WriteLine(IrJson.Serialize(rules, indented: true));
    }

    /// <summary>
    /// lowerlines in.tsv out.jsonl: each row's text (card, types, text per row) lowered with the grammar alone (no line overrides), one
    /// card's rules per output line: what the grammar leaves unmatched, for card-specific literals.
    /// </summary>
    public static void RunLines(string input, string output) => WriteLines(ReadLines(input), output);

    public static List<ProcessedDocument> ReadLines(string input)
    {
        var grammar = GlyphGrammar.Default;
        return File.ReadLines(input).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Split('\t')).ToList().AsParallel().AsOrdered()
            .Select(row => new ProcessedDocument(new Card { Name = row[0], Text = row[2], Types = row[1] }, grammar)).ToList();
    }

    /// <summary>What <see cref="ReadLines"/> read, lowered without overrides and written. (Called by reflection from <see cref="LowerStay"/>.)</summary>
    public static void WriteLines(List<ProcessedDocument> lines, string output)
    {
        var lowering = new CorpusLowering(overrides: LineOverrides.Empty);
        File.WriteAllLines(output, lines.AsParallel().AsOrdered().Select(x => IrJson.Serialize(lowering.Lower(x))).ToList());
    }
}
