namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"your commander": the commander a player owns, as something cast or found.</summary>
/// <exampledoc>Jeweled Lotus</exampledoc>
/// <examplecapture>your commander</examplecapture>
[Dependent]
public class YourCommander : Glyph
{
    public override Nib[] Nibs => ["your commander"];
}
