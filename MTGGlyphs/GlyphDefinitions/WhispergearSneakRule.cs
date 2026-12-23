namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Whispergear Sneak, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Whispergear Sneak</exampledoc>
/// <examplecapture>if you do, look at any unopened booster pack in the draft or any booster pack not being looked at by another player</examplecapture>
[TokenizationOrder(-9)]
public class WhispergearSneakRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, look at any unopened booster pack in the draft or any booster pack not being looked at by another player"];
}
