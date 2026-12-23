namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Puresteel Angel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Puresteel Angel</exampledoc>
/// <examplecapture>when {this} enters, exile all artifacts that aren't colorless</examplecapture>
[TokenizationOrder(-9)]
public class PuresteelAngelRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when", Nib.This, "enters, exile all artifacts that aren't colorless"];
}
