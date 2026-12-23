namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Herigast, Erupting Nullkite, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Herigast, Erupting Nullkite</exampledoc>
/// <examplecapture>when you cast this spell, you may exile your hand</examplecapture>
[TokenizationOrder(-9)]
public class HerigastEruptingNullkiteRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, you may exile your hand"];

    public string Reads => "when you cast this spell, you may exile all cards from your hand";
}
