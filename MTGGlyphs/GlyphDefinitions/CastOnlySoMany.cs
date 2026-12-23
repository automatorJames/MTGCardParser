namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A limit on what is cast from here on: "you can cast only one more spell this turn".</summary>
/// <exampledoc>Irencrag Feat</exampledoc>
/// <examplecapture>you can cast only one more spell this turn</examplecapture>
public class CastOnlySoMany : Glyph
{
    public override Nib[] Nibs => ["you can cast only", Prop(Count), "more", Plural("spell"), "this turn"];

    public Quantity Count { get; set; }
}
