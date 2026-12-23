namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Negative Zone Portal, held whole with what it means.</summary>
/// <exampledoc>Negative Zone Portal</exampledoc>
[WholeLine]
public class NegativeZonePortalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if there are four or more creature cards exiled with this artifact, flip a coin. if you lose the flip, sacrifice this artifact and return a card exiled with it at random to its owner's hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                Steps(
                    new Ir.Sacrifice(You, ThisCard),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.Manner.AtRandom],
                                With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                            1),
                        new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "it"))))))),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))),
            Ir.Comparison.GreaterOrEqual,
            4));
}
