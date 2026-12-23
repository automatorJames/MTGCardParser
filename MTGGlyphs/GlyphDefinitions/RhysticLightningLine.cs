namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rhystic Lightning, held whole with what it means.</summary>
/// <exampledoc>Rhystic Lightning</exampledoc>
[WholeLine]
public class RhysticLightningLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 4 damage to any target unless that permanent's controller or that player pays {2}. if they do, ", Nib.This, " deals 2 damage to the permanent or player"];

    // Literals RhysticLightningRule, RhysticLightningRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.UnlessPaid(
                new Ir.DealDamage(
                    ThisCard,
                    [new(4, new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]),
                new(
                    new Ir.PayMana(["{2}"]),
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that permanent's")))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "they")), "Did"),
                new Ir.DealDamage(ThisCard, [new(2, new Ir.Reference("#1", "the permanent or player"))]))));
}
