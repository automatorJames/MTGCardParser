namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Overpowering Attack, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Overpowering Attack</exampledoc>
/// <examplecapture>if it's your main phase, there is an additional combat phase after this phase, followed by an additional main phase</examplecapture>
[TokenizationOrder(-9)]
public class OverpoweringAttackRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it's your main phase, there is an additional combat phase after this phase, followed by an additional main phase"];
}
