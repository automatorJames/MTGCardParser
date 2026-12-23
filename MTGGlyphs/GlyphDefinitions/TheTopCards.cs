namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The top of a library just named: (shuffle your library, then exile) "the top four cards", (then reveal) "the top card".</summary>
/// <exampledoc>Hazoret's Undying Fury</exampledoc>
/// <examplecapture>the top four cards</examplecapture>
[Dependent]
public class TheTopCards : Glyph
{
    public override Nib[] Nibs => ["the top", Prop(Quantity), Plural("card")];

    [Optional]
    public Quantity? Quantity { get; set; }
}
