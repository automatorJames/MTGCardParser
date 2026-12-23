namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Stabwhisker the Odious, held whole with what it means.</summary>
/// <exampledoc>Stabwhisker the Odious</exampledoc>
[Fallback]
public class StabwhiskerTheOdiousRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each opponent's upkeep, that player loses 1 life for each card fewer than three in their hand"];

    // Rackling's count, as life lost and never less than none.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent, Binding: "#1"))),
        new Ir.LoseLife(
            new Ir.Reference("#1", "that player", "opponent"),
            new Ir.Arithmetic(
                new Ir.Arithmetic(
                    3,
                    "Minus",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer)))))),
                "Max",
                0)));
}
