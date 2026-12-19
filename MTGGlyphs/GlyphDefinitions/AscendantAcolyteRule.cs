namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ascendant Acolyte, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ascendant Acolyte</exampledoc>
/// <examplecapture>this creature enters with a +1/+1 counter on it for each +1/+1 counter among other creatures you control</examplecapture>
[TokenizationOrder(-1)]
public class AscendantAcolyteRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature enters with a +1/+1 counter on it for each +1/+1 counter among other creatures you control"];
}
