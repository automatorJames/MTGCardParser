namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Uvilda, Dean of Perfection, held whole with what it means.</summary>
/// <exampledoc>Uvilda, Dean of Perfection // Nassari, Dean of Expression</exampledoc>
[WholeLine]
public class UvildaDeanOfPerfectionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: you may exile an instant or sorcery card from your hand and put three refine counters on it. it gains \"at the beginning of your upkeep, if this card is exiled, remove a refine counter from it\" and \"when the last refine counter is removed from this card, if it's exiled, you may cast it. it costs {4} less to cast this way"];

    // Exile an instant or sorcery with three refine counters; one comes off each upkeep, and with the last you may cast it for {4} less.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Optional(
            Steps(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                            Zone: new("Hand", You)),
                        Binding: "#1")),
                new Ir.PutCounters(new Ir.Reference("#1", "it", "card"), new("refine", 3)),
                new Ir.Lasting(
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                        new Ir.Conditional(
                            new Ir.And(
                                [
                                    new Ir.IsInZone(new Ir.Reference("#1", "it", "card"), new("Exile")),
                                    new Ir.HasCountersCondition(
                                        new Ir.Reference("#1", "it", "card"),
                                        new("refine", 1, Bound: "OrMore"),
                                        Tense: "Has")]),
                            Steps(
                                new Ir.RemoveCounters(new Ir.Reference("#1", "it", "card"), new("refine", 1)),
                                new Ir.Conditional(
                                    new Ir.HasCountersCondition(
                                        new Ir.Reference("#1", "it", "card"),
                                        new("refine", 1, Bound: "OrMore"),
                                        true,
                                        "Has"),
                                    new Ir.Optional(
                                        new Ir.PlayCard(
                                            You,
                                            new Ir.Reference("#1", "it", "card"),
                                            ByPaying: new Ir.PayManaCostOf(new Ir.Reference("#1", "it", "card"), ["{4}"])),
                                        You))))),
                    new Ir.RestOfGame())),
            You));
}
