namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Conspiracy Theorist, held whole with what it means.</summary>
/// <exampledoc>Conspiracy Theorist</exampledoc>
[WholeLine]
public class ConspiracyTheoristLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you discard one or more nonland cards, you may exile one of them from your graveyard. if you do, you may cast it this turn"];

    // Triggers on any discard, the nonland restriction is applied to the exiled card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "DiscardsOneOrMoreCards"),
        new Ir.Optional(
            Steps(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land), Ir.AffectedThisWay.DiscardedThisWay],
                            Zone: new("Graveyard", You)),
                        1,
                        Binding: "#1")),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "it"), Duration: new Ir.ThisTurn()), You)),
            You));
}
