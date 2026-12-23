namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Garbage Fire, held whole with what it means.</summary>
/// <exampledoc>Garbage Fire</exampledoc>
[Fallback]
public class GarbageFireRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals damage to target creature equal to the highest number you noted for cards named ", Nib.This];

    // Nothing was drafted, so nothing was noted or set aside: a number noted is 0, and there is no such card, name or player.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(ThisCard, [new(0, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature])))]));
}
