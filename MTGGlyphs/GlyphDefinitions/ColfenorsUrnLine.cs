namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Colfenor's Urn, held whole with what it means.</summary>
/// <exampledoc>Colfenor's Urn</exampledoc>
[WholeLine]
public class ColfenorsUrnLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of the end step, if three or more cards have been exiled with this artifact, sacrifice it. if you do, return those cards to the battlefield under their owner's control"];

    // If 3+ cards are exiled with it, sacrifice it; if you do, return the cards exiled with it under their owners' control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer))),
        new Ir.Conditional(
            new Ir.CountCondition(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                Ir.Comparison.GreaterOrEqual,
                3),
            Steps(
                new Ir.Sacrifice(You, ThisCard),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")))))));
}
