namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Land Grant, held whole with what it means.</summary>
/// <exampledoc>Land Grant</exampledoc>
[WholeLine]
public class LandGrantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you have no land cards in hand, you may reveal your hand rather than pay this spell's mana cost"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], [CardType.Land], Zone: new("Hand", You)))),
                Ir.Comparison.Equal,
                0),
            new Ir.AlternativeCostOffer(
                new(
                    new Ir.ActionCost(
                        new Ir.Reveal(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))),
                    "ThisSpellsManaCost"))));
}
