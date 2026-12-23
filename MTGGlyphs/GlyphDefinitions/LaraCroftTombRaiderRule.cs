namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lara Croft, Tomb Raider, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Lara Croft, Tomb Raider</exampledoc>
/// <examplecapture>raid — at end of combat on your turn, if you attacked this turn, create a treasure token</examplecapture>
[TokenizationOrder(-9)]
public class LaraCroftTombRaiderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["raid — at end of combat on your turn, if you attacked this turn, create a treasure token"];
}
