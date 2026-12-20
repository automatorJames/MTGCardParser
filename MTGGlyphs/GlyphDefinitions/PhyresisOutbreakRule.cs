namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phyresis Outbreak, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Phyresis Outbreak</exampledoc>
/// <examplecapture>then each creature your opponents control gets -1/-1 until end of turn for each poison counter its controller has</examplecapture>
[TokenizationOrder(-1)]
public class PhyresisOutbreakRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then each creature your opponents control gets -1/-1 until end of turn for each poison counter its controller has"];
}
