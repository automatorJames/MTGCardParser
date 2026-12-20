namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The Planechase vote: "will of the planeswalkers — starting with you, each player votes for planeswalk or chaos". Without a planar deck it changes nothing.</summary>
/// <exampledoc>Path of the Animist</exampledoc>
/// <examplecapture>will of the planeswalkers — starting with you, each player votes for planeswalk or chaos</examplecapture>
public class WillOfThePlaneswalkers : Glyph
{
    public override Nib[] Nibs => ["will of the planeswalkers", "—", "starting with you, each player votes for planeswalk or chaos"];
}
