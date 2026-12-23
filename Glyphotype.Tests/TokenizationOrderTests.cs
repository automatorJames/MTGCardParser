using Glyphotype.Tokenizers;

namespace Glyphotype.Tests;

/// <summary>The order glyphs are tried in, and the finder of the texts it says too little about, on glyphs written for each test.</summary>
public class TokenizationOrderTests
{
    static GlyphGrammar Grammar(string source) => new(SourceCompiler.Compile("namespace Order;\n" + source).GetTypes().Where(x => x.IsPublic));

    static string Glyph(string name, string pattern, string attributes = "", string markers = "") =>
        $"{attributes} public class {name} : Glyph{markers} {{ public override Nib[] Nibs => [Pattern(@\"{pattern}\")]; }}\n";

    static string[] Order(string source) => Grammar(source).TopLevelTypes.Select(x => x.Name).ToArray();

    [Fact]
    public void Places_come_before_marks_and_marks_before_names() =>
        Assert.Equal(["W", "B", "D", "C", "A", "F", "R"], Order(
            Glyph("R", "r", "[LastResort]") + Glyph("F", "f", "[Fallback]") + Glyph("W", "w", "[WholeLine]")
            + Glyph("A", "a", "[YieldsTo(typeof(C))]") + Glyph("B", "b") + Glyph("C", "c", "[YieldsTo(typeof(D))]") + Glyph("D", "d")));

    [Fact]
    public void A_glyph_yields_to_a_marker_or_to_all_but_those_that_do_too() =>
        Assert.Equal(["D", "E", "C", "A", "B"], Order("public interface IMark { }\n"
            + Glyph("A", "a", "[YieldsTo(typeof(Glyph))]") + Glyph("B", "b", "[YieldsTo(typeof(Glyph), typeof(A))]")
            + Glyph("C", "c", "[YieldsTo(typeof(IMark))]") + Glyph("D", "d") + Glyph("E", "e", markers: ", IMark")));

    [Fact]
    public void A_glyph_that_is_named_is_stronger_than_a_marker() =>
        Assert.Equal(["C", "A", "B"], Order(Glyph("A", "a", "[YieldsTo(typeof(Glyph))]") + Glyph("B", "b", "[YieldsTo(typeof(A))]") + Glyph("C", "c")));

    [Fact]
    public void Marks_in_a_circle_are_an_error()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Grammar(Glyph("A", "a", "[YieldsTo(typeof(B))]") + Glyph("B", "b", "[YieldsTo(typeof(C))]") + Glyph("C", "c", "[YieldsTo(typeof(A))]")));
        Assert.Contains("in a circle: A -> B -> C -> A", error.Message);
    }

    [Fact]
    public void A_mark_that_says_nothing_is_an_error()
    {
        Assert.Contains("yields to itself", Assert.Throws<InvalidOperationException>(() => Grammar(Glyph("A", "a", "[YieldsTo(typeof(A))]"))).Message);
        Assert.Contains("place is Fallback", Assert.Throws<InvalidOperationException>(() => Grammar(Glyph("A", "a", "[YieldsTo(typeof(B))]") + Glyph("B", "b", "[Fallback]"))).Message);
    }

    [Fact]
    public void A_dependent_glyph_has_no_other_place() =>
        Assert.Contains("both [Dependent] and [Fallback]", Assert.ThrowsAny<Exception>(() => Grammar(Glyph("A", "a") + Glyph("B", "b", "[Dependent, Fallback]"))).Message);

    const string _frame = "public class Frame : Glyph { public override Nib[] Nibs => [\"so\", Prop(What)]; public DynamicGlyph What { get; set; } }\n";

    static string[] Ties(GlyphGrammar grammar, string text) =>
        new TieFinder(grammar).Find(Read(grammar, text).Lines[0]).Select(x => $"{x.Taken.Name}/{x.Other.Name}").Order(StringComparer.Ordinal).ToArray();

    static ProcessedDocument Read(GlyphGrammar grammar, string text) => new(new TestDocument(TestDocument.Unnamed, text, []), grammar);

    [Fact]
    public void A_tie_is_found_at_a_clause_and_in_a_slot()
    {
        var grammar = Grammar(_frame + Glyph("A", "cats nap") + Glyph("B", "cats \\\\w+".Replace("\\\\", "\\")) + Glyph("C", "dogs nap"));

        Assert.Equal(["A/B"], Ties(grammar, "cats nap."));
        Assert.Equal(["A/B"], Ties(grammar, "so cats nap."));
        Assert.Empty(Ties(grammar, "cats run."));
        Assert.Empty(Ties(grammar, "so dogs nap."));
    }

    [Fact]
    public void A_mark_or_a_place_settles_a_tie()
    {
        Assert.Empty(Ties(Grammar(Glyph("A", "cats nap", "[YieldsTo(typeof(B))]") + Glyph("B", "cats nap")), "cats nap."));
        Assert.Empty(Ties(Grammar(Glyph("A", "cats nap", "[YieldsTo(typeof(B))]") + Glyph("B", "cats run", "[YieldsTo(typeof(C))]") + Glyph("C", "cats nap")), "cats nap."));
        Assert.Empty(Ties(Grammar(Glyph("A", "cats nap", "[Fallback]") + Glyph("B", "cats nap")), "cats nap."));
        Assert.Equal(["A/B"], Ties(Grammar(Glyph("A", "cats nap", "[Fallback]") + Glyph("B", "cats nap", "[Fallback]")), "cats nap."));
    }

    [Fact]
    public void A_document_is_reread_with_the_other_glyph_of_a_tie()
    {
        var grammar = Grammar(_frame + Glyph("A", "cats nap") + Glyph("B", "cats nap") + Glyph("C", "dogs nap"));
        var finder = new TieFinder(grammar);
        var document = Read(grammar, "so cats nap. cats nap.\n\ndogs nap.");
        var tie = Assert.Single(finder.Find(document.Lines[0]));
        var reread = TieFinder.Reread(document, finder.Otherwise(tie), tie);

        static string[] Types(ProcessedLine line) => line.MatchedCaptureTraceRoots.SelectMany(x => x.EffectiveChildren.Select(y => y.ClrValue).OfType<DynamicGlyph>().Select(y => y.ResolvedType).Append(x.RootNode.Navigation.NodeType)).Select(x => x.Name).ToArray();

        Assert.Equal(["A", "Frame", "A"], Types(document.Lines[0]));
        Assert.Equal(["B", "Frame", "B"], Types(reread.Lines[0]));
        Assert.Same(document.Lines[1], reread.Lines[1]);
    }
}
