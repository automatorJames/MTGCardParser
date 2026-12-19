namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cavern-Hoard Dragon, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Cavern-Hoard Dragon</exampledoc>
/// <examplecapture>this spell costs {x} less to cast, where x is the greatest number of artifacts an opponent controls</examplecapture>
[TokenizationOrder(-1)]
public class CavernHoardDragonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {x} less to cast, where x is the greatest number of artifacts an opponent controls"];
}
