namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Baldin, Century Herdmaster, held whole with what it means.</summary>
/// <exampledoc>Baldin, Century Herdmaster</exampledoc>
[Fallback]
public class BaldinCenturyHerdmasterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever baldin attacks, up to one hundred target creatures each get +0/+x until end of turn, where x is the number of cards in your hand"];

    // Abandon Reason's up-to-N targets, a hundred of them, each +0/+x by the cards in your hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.LetVariable(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 100, true, Binding: "#1"),
                0,
                new Ir.Variable("X"),
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            "X",
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))));
}
