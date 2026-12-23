namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an object doesn't have, after its noun: "that doesn't have first strike, double strike, vigilance, or haste", "that doesn't have a +1/+1 counter on it", "that doesn't have the same name as a token you control".</summary>
/// <exampledoc>Path of Mettle</exampledoc>
/// <examplecapture>that doesn't have first strike, double strike, vigilance, or haste</examplecapture>
[Dependent]
public class ThatDoesNotHave : Glyph
{
    public override Nib[] Nibs => [Pattern("that (?:doesn't|don't) have"), Prop(What)];

    public OneOf<TheSameNameAs, CountersOnItself, ManyOf<Keyword>, Keyword?> What { get; set; }
}
