namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Raise the Palisade, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Raise the Palisade</exampledoc>
/// <examplecapture>return all creatures that aren't of the chosen type to their owners' hands</examplecapture>
[TokenizationOrder(-9)]
public class RaiseThePalisadeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return all creatures that aren't of the chosen type to their owners' hands"];
}
