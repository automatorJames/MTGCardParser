namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Custodi Peacekeeper, held whole with what it means.</summary>
/// <exampledoc>Custodi Peacekeeper</exampledoc>
[Fallback]
public class CustodiPeacekeeperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{w}, {t}: tap target creature with power less than or equal to the highest number you noted for cards named ", Nib.This];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{w}"]), new Ir.TapSelf()],
        new Ir.Tap(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], With: [new Ir.CharacteristicBound(["Power"], 0, Ir.Comparison.LessOrEqual)]))));
}
