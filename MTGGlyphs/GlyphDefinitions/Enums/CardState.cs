namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What may be said of a card as a card: that it has two faces.</summary>
/// <exampledoc>The Golden-Gear Colossus</exampledoc>
/// <examplecapture>double-faced</examplecapture>
public enum CardState
{
    [RegexPattern("double-faced")]
    DoubleFaced
}
