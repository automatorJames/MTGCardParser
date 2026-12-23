namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Spirit of Resilience, held whole with what it means.</summary>
/// <exampledoc>Spirit of Resilience</exampledoc>
[Fallback]
public class SpiritOfResilienceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more cards leave your graveyard, put a +1/+1 counter on this creature, then you may have this creature become a copy of an artifact or creature card from among those cards until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card]), new Ir.Special("OneOrMore"), Binding: "#1"),
            ["LeaveYourGraveyard"]),
        Steps(
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.Optional(
                new Ir.BecomeCopy(
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards")),
                                new Ir.QualifierChoice([CardType.Artifact, CardType.Creature])]),
                        1),
                    "Becomes",
                    new Ir.ThisTurn()),
                You)));
}
