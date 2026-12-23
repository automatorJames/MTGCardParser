namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dark Matter Manipulator, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dark Matter Manipulator</exampledoc>
[Fallback]
public class DarkMatterManipulatorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature gets +2/+0 for every seven cards in your graveyard"];

    // Whole sevens: the count divided by seven, rounded down.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            ThisCard,
            new Ir.Product(
                2,
                new Ir.Arithmetic(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                    "DividedBy",
                    7)),
            0));
}
