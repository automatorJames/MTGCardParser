namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Helm of Obedience, held whole with what it means.</summary>
/// <exampledoc>Helm of Obedience</exampledoc>
[WholeLine]
public class HelmOfObedienceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: target opponent mills a card, then repeats this process until a creature card or x cards have been put into their graveyard this way, whichever comes first. if one or more creature cards were put into that graveyard this way, sacrifice this artifact and put one of them onto the battlefield under your control. x can't be 0"];

    // Mill to a creature or x cards; the creature is yours for the Helm.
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
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]))),
                new Ir.Variable("X")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature])),
                    "Revealed"),
                Steps(
                    new Ir.ChangeZone(new Ir.Reference(null, "it"), new("Battlefield"), UnderControlOf: You),
                    new Ir.Sacrifice(You, ThisCard))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRestRevealed])),
                new("Graveyard", Player(Ir.PlayerKind.ThatPlayer)))));
}
