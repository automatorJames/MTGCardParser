namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Illusionary Informant, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Illusionary Informant</exampledoc>
/// <examplecapture>during the draft, you may turn this card face down</examplecapture>
[TokenizationOrder(-9)]
public class IllusionaryInformantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during the draft, you may turn this card face down"];
}
