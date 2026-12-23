namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Lands that nobody can play: "lands with the chosen name can't be played".</summary>
/// <exampledoc>Conjurer's Ban</exampledoc>
/// <examplecapture>lands with the chosen name can't be played</examplecapture>
public class LandsCantBePlayed : Glyph
{
    public override Nib[] Nibs => ["lands", Prop(With), "can't be played"];

    public WithQualifier With { get; set; }
}
