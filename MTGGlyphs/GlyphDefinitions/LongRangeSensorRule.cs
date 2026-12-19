namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Long-Range Sensor, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Long-Range Sensor</exampledoc>
/// <examplecapture>whenever you attack a player, put a charge counter on this artifact</examplecapture>
[TokenizationOrder(-1)]
public class LongRangeSensorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack a player, put a charge counter on this artifact"];
}
