namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lantern Flare, held whole with what it means.</summary>
/// <exampledoc>Lantern Flare</exampledoc>
[WholeLine]
public class LanternFlareLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage to target creature or planeswalker and you gain x life. x is the number of creatures you control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature, CardType.Planeswalker])))]),
            new Ir.GainLife(
                You,
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))))));
}
