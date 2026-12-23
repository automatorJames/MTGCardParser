namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Leyline Tyrant, held whole with what it means.</summary>
/// <exampledoc>Leyline Tyrant</exampledoc>
[WholeLine]
public class LeylineTyrantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, you may pay any amount of {r}. when you do, it deals that much damage to any target"];

    // The red-only payment and the reflexive trigger are folded into the resolution.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayAnyAmount("Mana"), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.DealDamage(
                    ThisCard,
                    [new(new Ir.Special("ThatMuch"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]))));
}
