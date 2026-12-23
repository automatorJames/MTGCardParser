namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hedron Alignment, held whole with what it means.</summary>
/// <exampledoc>Hedron Alignment</exampledoc>
[WholeLine]
public class HedronAlignmentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, you may reveal your hand. if you do, you win the game if you own a card named ", Nib.This, " in exile, in your hand, in your graveyard, and on the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Optional(
            Steps(
                new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                new Ir.Conditional(
                    new Ir.And(
                        [
                            new Ir.ThereAre(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        Controller: new(You, "Own"),
                                        With: [new Ir.Named("Hedron Alignment")],
                                        Zone: new("Exile")))),
                            new Ir.ThereAre(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        Controller: new(You, "Own"),
                                        With: [new Ir.Named("Hedron Alignment")],
                                        Zone: new("Hand", You)))),
                            new Ir.ThereAre(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        Controller: new(You, "Own"),
                                        With: [new Ir.Named("Hedron Alignment")],
                                        Zone: new("Graveyard", You)))),
                            new Ir.ThereAre(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [CardType.Permanent],
                                        Controller: new(You, "Own"),
                                        With: [new Ir.Named("Hedron Alignment")])))]),
                    new Ir.GameOutcome(You, "Win"))),
            You));
}
