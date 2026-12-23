namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Withering Wisps, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Withering Wisps</exampledoc>
[Fallback]
public class WitheringWispsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["activate no more times each turn than the number of snow swamps you control"];

    // The per-turn activation limit from snow swamps is not represented.
    public Ir.IrNode Means => new Ir.ActivationLimits(
        [
            new(
                "TimesEachTurn",
                Times: new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([LandType.Swamp], [Supertype.Snow], YouControl))))]);
}
