namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A hand of one size or another: "you have exactly zero or seven cards in hand".</summary>
/// <exampledoc>The Biblioplex</exampledoc>
/// <examplecapture>you have exactly zero or seven cards in hand</examplecapture>
[Dependent]
public class HandSizeEither : Glyph
{
    public override Nib[] Nibs => ["you have exactly", Prop(One), "or", Prop(Other), "cards in hand"];

    public Quantity One { get; set; }

    public Quantity Other { get; set; }
}
