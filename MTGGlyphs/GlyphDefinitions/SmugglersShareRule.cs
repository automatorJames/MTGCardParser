namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Smuggler's Share, held whole with what it means.</summary>
/// <exampledoc>Smuggler's Share</exampledoc>
[Fallback]
public class SmugglersShareRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, draw a card for each opponent who drew two or more cards this turn, then create a treasure token for each opponent who had two or more lands enter the battlefield under their control this turn"];

    // No intervening condition: looked at as it resolves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.Conditional(
                new Ir.Happened(
                    new Ir.PlayerAction(
                        Player(Ir.PlayerKind.AnyOpponent),
                        "Drew",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card])),
                        Count: new Ir.Bound(2, Ir.Comparison.GreaterOrEqual)),
                    "ThisTurn"),
                new Ir.Draw(You, 1)),
            new Ir.Conditional(
                new Ir.Happened(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CardType.Land]),
                            new Ir.Bound(2, Ir.Comparison.GreaterOrEqual),
                            Binding: "#1"),
                        ["EntersTheBattlefield"],
                        Player(Ir.PlayerKind.AnyOpponent)),
                    "ThisTurn"),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1))));
}
