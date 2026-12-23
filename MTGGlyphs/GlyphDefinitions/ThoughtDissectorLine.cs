namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thought Dissector, held whole with what it means.</summary>
/// <exampledoc>Thought Dissector</exampledoc>
[WholeLine]
public class ThoughtDissectorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: target opponent reveals cards from the top of their library until an artifact card or x cards are revealed, whichever comes first. if an artifact card is revealed this way, put it onto the battlefield under your control and sacrifice this artifact. put the rest of the revealed cards into that player's graveyard"];

    // Reveal up to x of the opponent's cards until an artifact; steal it and sacrifice this; mill the rest.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{x}"]), new Ir.TapSelf()],
        Steps(
            new Ir.RevealUntil(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                "Reveal",
                new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")),
                new Ir.PlayerAction(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    "Reveal",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Artifact]))),
                new Ir.Variable("X")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Artifact])),
                    "Revealed"),
                Steps(
                    new Ir.ChangeZone(new Ir.Reference(null, "it"), new("Battlefield"), UnderControlOf: You),
                    new Ir.Sacrifice(You, ThisCard))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRestRevealed])),
                new("Graveyard", Player(Ir.PlayerKind.ThatPlayer)))));
}
