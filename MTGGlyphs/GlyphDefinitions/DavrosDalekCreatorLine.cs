namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Davros, Dalek Creator, held whole with what it means.</summary>
/// <exampledoc>Davros, Dalek Creator</exampledoc>
[WholeLine]
public class DavrosDalekCreatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, create a 3/3 black dalek artifact creature token with menace if an opponent lost 3 or more life this turn. then each opponent who lost 3 or more life this turn faces a villainous choice — you draw a card, or that player discards a card"];

    // At the beginning of your end step, if an opponent lost 3 or more life this turn, create a 3/3 black dalek artifact creature token with menace, then each opponent faces a villainous choice — you draw a card, or that player discards a card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.PlayerAction(
                    Player(Ir.PlayerKind.AnyOpponent),
                    "LostLife",
                    Count: new Ir.Bound(3, Ir.Comparison.GreaterOrEqual)),
                "ThisTurn"),
            Steps(
                new Ir.CreateTokens(
                    new Ir.TokenSpec(["Artifact", "Creature"], ["Dalek"], ["Black"], 3, 3, Keywords: [new("Menace")]),
                    1),
                new Ir.ChoiceOf(
                    [new Ir.Draw(You, 1), new Ir.Discard(new Ir.Reference(null, "that player"), 1)],
                    Chooser: Player(Ir.PlayerKind.EachOpponent)))));
}
