namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phyrexian Purge, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Phyrexian Purge</exampledoc>
[Fallback]
public class PhyrexianPurgeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs 3 life more to cast for each target"];

    // Paid with the targets chosen; targets beyond the life there is to pay for are let go (Casting.LifeShort).
    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.PayCost(
                new Ir.PayLife(
                    new Ir.Product(3, new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Target]))))))));
}
