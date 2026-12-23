namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player targeted where they are first named: "(cards) target opponent (discarded this turn)".</summary>
/// <exampledoc>Dream Salvage</exampledoc>
/// <examplecapture>target opponent</examplecapture>
[Dependent]
[Referent]
public class TargetedPlayerName : Glyph
{
    public override Nib[] Nibs => [Alt("target opponent", "target player")];

}
