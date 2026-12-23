namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Malignant Growth, held whole with what it means.</summary>
/// <exampledoc>Malignant Growth</exampledoc>
[WholeLine]
public class MalignantGrowthLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each opponent's draw step, that player draws an additional card for each growth counter on this enchantment, then this enchantment deals damage to the player equal to the number of cards they drew this way"];

    // A card for each growth counter, then damage for the cards drawn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("DrawStep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent, Binding: "#1"))),
        Steps(
            new Ir.Draw(
                new Ir.Reference("#1", "that player"),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Counter],
                            [new("growth", Vocabulary: "CounterKind")],
                            With: [new Ir.Related(Ir.Relation.On, ThisCard)])))),
            new Ir.DealDamage(ThisCard, [new(new Ir.Special("ThatMany"), new Ir.Reference("#1", "that player"))])));
}
