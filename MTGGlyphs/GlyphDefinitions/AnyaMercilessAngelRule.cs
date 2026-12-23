namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Anya, Merciless Angel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Anya, Merciless Angel</exampledoc>
/// <examplecapture>anya gets +3/+3 for each opponent whose life total is less than half their starting life total</examplecapture>
[TokenizationOrder(-9)]
public class AnyaMercilessAngelRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["anya gets +3/+3 for each opponent whose life total is less than half their starting life total"];
}
