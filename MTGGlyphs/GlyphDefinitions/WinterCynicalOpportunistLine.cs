namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Winter, Cynical Opportunist, held whole with what it means.</summary>
/// <exampledoc>Winter, Cynical Opportunist</exampledoc>
[WholeLine]
public class WinterCynicalOpportunistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — at the beginning of your end step, you may exile any number of cards from your graveyard with four or more card types among them. if you do, put a permanent card from among them onto the battlefield with a finality counter on it"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Delirium",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
            Steps(
                new Ir.Optional(new Ir.ExileFromGraveyardTotaling(4, Measure: "CardTypes"), You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Permanent],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                            1),
                        new("Battlefield"),
                        With: [new Ir.PutCounters(null, new("finality", 1))])))));
}
