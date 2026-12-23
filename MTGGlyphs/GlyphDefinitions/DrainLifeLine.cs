namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Drain Life, held whole with what it means.</summary>
/// <exampledoc>Drain Life</exampledoc>
[WholeLine]
public class DrainLifeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage to any target. you gain life equal to the damage dealt, but not more life than the player's life total before the damage was dealt, the planeswalker's loyalty before the damage was dealt, or the creature's toughness"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]),
            new Ir.GainLife(You, new Ir.AmountThisWay("DamageDealtUpToWhatItHad"))));
}
