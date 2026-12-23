namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The last card of a library: "the bottom card of your library", "the bottom card of their library".</summary>
/// <exampledoc>Grenzo, Dungeon Warden</exampledoc>
/// <examplecapture>the bottom card of your library</examplecapture>
[Dependent]
public class BottomCardOfLibrary : Glyph
{
    public override Nib[] Nibs => ["the bottom card of", Prop(Owner), "library"];

    public Owner Owner { get; set; }
}
