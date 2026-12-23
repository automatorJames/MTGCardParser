namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sanctifier en-Vec, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Sanctifier en-Vec</exampledoc>
/// <examplecapture>when this creature enters, exile all cards that are black or red from all graveyards</examplecapture>
[TokenizationOrder(-9)]
public class SanctifierEnVecRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, exile all cards that are black or red from all graveyards"];
}
