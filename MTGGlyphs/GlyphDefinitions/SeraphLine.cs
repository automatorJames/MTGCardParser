namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Seraph, held whole with what it means.</summary>
/// <exampledoc>Seraph</exampledoc>
[WholeLine]
public class SeraphLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature dealt damage by this creature this turn dies, put that card onto the battlefield under your control at the beginning of the next end step. sacrifice the creature when you lose control of this creature"];

    // The card returns at the next end step; losing control of this creature sacrifices it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    [Ir.DamageHistory.DealtDamageThisTurn],
                    With: [new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)]),
                Binding: "#2"),
            ["Dies"]),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
            Steps(
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("Battlefield"), UnderControlOf: You),
                new Ir.Delayed(
                    new Ir.ObjectEvent(ThisCard, ["ControlLost"]),
                    new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))))));
}
