namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Desynchronization, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Desynchronization</exampledoc>
/// <examplecapture>return each nonland permanent that's not historic to its owner's hand</examplecapture>
[TokenizationOrder(-1)]
public class DesynchronizationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return each nonland permanent that's not historic to its owner's hand"];
}
