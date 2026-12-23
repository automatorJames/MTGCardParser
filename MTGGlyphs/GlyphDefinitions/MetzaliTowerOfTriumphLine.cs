namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Metzali, Tower of Triumph, held whole with what it means.</summary>
/// <exampledoc>Metzali, Tower of Triumph</exampledoc>
[WholeLine]
public class MetzaliTowerOfTriumphLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{w}, {t}: choose a creature at random that attacked this turn. destroy that creature"];

    // One creature that attacked this turn, taken at random (as Cinderheart Giant's), destroyed.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{w}"]), new Ir.TapSelf()],
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    [Ir.Manner.AtRandom],
                    With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Attacked"]), "ThisTurn"))]),
                Binding: "#1")));
}
