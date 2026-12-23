using Glyphotype.GlyphPrimitives;
using MTGGlyphs.GlyphDefinitions;

namespace MTGRulesIR.Tests;

/// <summary>What the card-specific glyphs say of themselves (<see cref="ICardSpecific.Reads"/>, <see cref="ICardSpecific.Means"/>), each checked without a card.</summary>
[Collection(nameof(GrammarCollection))]
public class CardSpecificTests(GrammarFixture fixture)
{
    static readonly List<(ICardSpecific Glyph, string Clause)> _entries =
        typeof(ICardSpecific).Assembly.GetTypes()
            .Where(x => x.IsAssignableTo(typeof(ICardSpecific)) && !x.IsAbstract)
            .Select(x => (Glyph)Activator.CreateInstance(x))
            .Where(x => x is ICardSpecific { Reads: not null } or ICardSpecific { Means: not null })
            .Select(x => ((ICardSpecific)x, string.Concat(x.Nibs.Select(nib => nib.ToString()))))
            .ToList();

    static string Name(ICardSpecific glyph) => glyph.GetType().Name;

    static List<string> Lacking(IEnumerable<IrNode> nodes) =>
        nodes.SelectMany(x => OpaqueNodes.In(x).Select(y => $"\"{y.Text}\" ({y.Glyph})").Concat(OpenSlots.In(x))).ToList();

    /// <summary>An entry says one or the other: with both, the IR would never be used.</summary>
    [Fact]
    public void An_entry_is_other_words_or_IR_and_not_both() =>
        Assert.Empty(_entries.Where(x => x.Glyph.Reads is not null && x.Glyph.Means is not null).Select(x => Name(x.Glyph)));

    [Fact]
    public void Written_IR_is_complete_and_in_the_vocabularies() =>
        Assert.Empty(_entries.Where(x => x.Glyph.Means is not null).Select(x => (Name(x.Glyph), Lacking: Lacking([x.Glyph.Means]))).Where(x => x.Lacking.Count > 0)
            .Select(x => $"{x.Item1}: {string.Join(", ", x.Lacking)}"));

    [Fact]
    public void Other_words_are_ones_the_grammar_reads() =>
        Assert.Empty(_entries.AsParallel().Where(x => x.Glyph.Reads is not null).Select(x => (Name(x.Glyph), Lines: fixture.Lower(x.Glyph.Reads).Lines))
            .Where(x => x.Lines.Count != 1 || x.Lines[0].Abilities.Count == 0 || Lacking(x.Lines[0].Abilities).Count > 0)
            .Select(x => $"{x.Item1}: {string.Join(", ", x.Lines.SelectMany(line => Lacking(line.Abilities)))}"));

    /// <summary>
    /// The clause read by the grammar as it is without these glyphs: once that gives what the entry says, the glyph has done its work and is to be deleted.
    /// (Where the grammar reads the clause completely and otherwise, the entry stays: it says what the reading gets wrong.)
    /// </summary>
    [Fact]
    public void An_entry_the_grammar_has_caught_up_with_is_deleted()
    {
        var written = _entries.Select(x => x.Glyph.GetType()).ToHashSet();
        var without = new GlyphGrammar(typeof(ICardSpecific).Assembly.GetTypes().Where(x => !written.Contains(x)));

        Assert.Empty(_entries.AsParallel().Where(x =>
        {
            var plain = fixture.Lowering.Lower(new ProcessedDocument(new Card { Name = "Sample", Text = x.Clause, Types = "Creature" }, without));
            return Lacking(plain.Lines.SelectMany(line => line.Abilities)).Count == 0 && Said(plain) == Said(fixture.Lower(x.Clause));
        }).Select(x => Name(x.Glyph)));
    }

    static string Said(CardRules rules) => string.Join("\n", rules.Lines.SelectMany(x => x.Abilities).Select(x => IrJson.Serialize<Ability>(x)));
}
