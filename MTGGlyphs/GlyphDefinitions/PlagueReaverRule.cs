namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Plague Reaver, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Plague Reaver</exampledoc>
/// <examplecapture>at the beginning of your end step, sacrifice each other creature you control</examplecapture>
[TokenizationOrder(-1)]
public class PlagueReaverRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, sacrifice each other creature you control"];
}
