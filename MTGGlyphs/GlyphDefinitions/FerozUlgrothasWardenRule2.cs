namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Feroz, Ulgrotha's Warden, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Feroz, Ulgrotha's Warden</exampledoc>
/// <examplecapture>(it's a {6} artifact with "creature spells cost {2} more to cast</examplecapture>
[TokenizationOrder(-9)]
public class FerozUlgrothasWardenRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(it's a {6} artifact with \"creature spells cost {2} more to cast"];
}
