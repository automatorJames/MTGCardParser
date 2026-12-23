namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Three cards looked at, each put somewhere: "put one of those cards into your hand, one into your graveyard, and one on the bottom of your library".</summary>
/// <exampledoc>Moment of Truth</exampledoc>
/// <examplecapture>put one of those cards into your hand, one into your graveyard, and one on the bottom of your library</examplecapture>
public class PutOneEach : Glyph
{
    public override Nib[] Nibs => ["put one of", Alt("those cards", "them"), Prop(First), ", one", Prop(Second), ", and one", Prop(Third)];

    public OneOf<LibraryPlacement, IntoZone> First { get; set; }

    public OneOf<LibraryPlacement, IntoZone> Second { get; set; }

    public OneOf<LibraryPlacement, IntoZone> Third { get; set; }
}
