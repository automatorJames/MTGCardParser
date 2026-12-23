namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A modal ability no two of whose chosen modes may have the same player as their target: "each mode must target a different player".</summary>
/// <exampledoc>Vindictive Lich</exampledoc>
/// <examplecapture>each mode must target a different player</examplecapture>
public class ModesTargetDifferentPlayers : Glyph
{
    public override Nib[] Nibs => ["each mode must target a different player"];
}
