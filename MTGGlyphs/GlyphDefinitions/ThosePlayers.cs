namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The players spoken of before, as whom something is said of each of: "those players".</summary>
/// <exampledoc>Court of Cunning</exampledoc>
/// <examplecapture>those players</examplecapture>
[Dependent]
public class ThosePlayers : Glyph
{
    public override Nib[] Nibs => ["those players"];
}
