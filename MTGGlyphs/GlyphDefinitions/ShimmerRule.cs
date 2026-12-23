namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shimmer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shimmer</exampledoc>
[Fallback]
public class ShimmerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each land of the chosen type has phasing"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Land], With: [new Ir.OfChosen("OfTheChosenType")])),
            Keywords: [new("Phasing")]));
}
