namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Next of Kin, held whole with what it means.</summary>
/// <exampledoc>Next of Kin</exampledoc>
[WholeLine]
public class NextOfKinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when enchanted creature dies, you may put a creature card you own with lesser mana value from your hand or from the command zone onto the battlefield. if you do, return this card to the battlefield attached to that creature at the beginning of the next end step"];

    // Without a commander: from the hand only.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            new(You, "Own"),
                            [
                                new Ir.CharacteristicCompared(
                                    "ManaValue",
                                    Ir.Comparison.Less,
                                    new Ir.Reference("#1", "it"),
                                    "ManaValue")],
                            new("Hand", You)),
                        Binding: "#2"),
                    new("Battlefield")),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                    new Ir.ChangeZone(
                        ThisCard,
                        new("Battlefield"),
                        With: [new Ir.Attach(ThisCard, new Ir.Reference("#2", "that creature"))])))));
}
