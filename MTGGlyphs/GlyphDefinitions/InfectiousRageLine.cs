namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Infectious Rage, held whole with what it means.</summary>
/// <exampledoc>Infectious Rage</exampledoc>
[WholeLine]
public class InfectiousRageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when enchanted creature dies, choose a creature at random this aura can enchant. return this card to the battlefield attached to that creature"];

    // When enchanted creature dies, if an enchantable creature exists, return this aura attached to one at random.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["Dies"]),
        new Ir.Conditional(
            new Ir.CountCondition(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], With: [new Ir.Related(Ir.Relation.CouldEnchant, ThisCard)])),
                Ir.Comparison.GreaterOrEqual,
                1),
            new Ir.ChangeZone(
                ThisCard,
                new("Battlefield"),
                With: [
                    new Ir.Attach(
                        ThisCard,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Creature],
                                [Ir.Manner.AtRandom],
                                With: [new Ir.Related(Ir.Relation.CouldEnchant, ThisCard)])))])));
}
