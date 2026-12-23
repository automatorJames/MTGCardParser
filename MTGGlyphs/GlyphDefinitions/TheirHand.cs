namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"their hand", as what a player discarded.</summary>
/// <exampledoc>Snort</exampledoc>
/// <examplecapture>their hand</examplecapture>
[Dependent]
public class TheirHand : Glyph
{
    public override Nib[] Nibs => ["their hand"];
}
