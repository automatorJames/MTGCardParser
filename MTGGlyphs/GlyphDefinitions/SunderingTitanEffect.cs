namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Sundering Titan, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sundering Titan</exampledoc>
[Dependent]
public class SunderingTitanEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a land of each basic land type, then destroy those lands"];

    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.Union(
            [
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Plains])),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Island])),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Swamp])),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Mountain])),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Forest]))]));
}
