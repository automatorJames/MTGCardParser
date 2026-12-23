namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lava Burst, held whole with what it means.</summary>
/// <exampledoc>Lava Burst</exampledoc>
[WholeLine]
public class LavaBurstLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage to any target. if ", Nib.This, " would deal damage to a creature, that damage can't be prevented or dealt instead to another permanent or player"];

    // The damage is unpreventable whatever it hits, and redirection is not represented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]),
            new Ir.DamageCantBePrevented(
                "The",
                To: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])),
                NoRedirect: true)));
}
