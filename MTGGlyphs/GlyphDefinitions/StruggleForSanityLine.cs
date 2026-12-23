namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Struggle for Sanity, held whole with what it means.</summary>
/// <exampledoc>Struggle for Sanity</exampledoc>
[WholeLine]
public class StruggleForSanityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent reveals their hand. that player exiles a card from it, then you exile a card from it. repeat this process until all cards in that hand have been exiled. that player returns the cards they exiled this way to their hand and puts the rest into their graveyard"];

    // They exile one, you exile one, until their hand is empty; they keep the ones they exiled, the rest go to the graveyard.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Reveal(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer)))))),
            new Ir.SpellAbility(
                Steps(
                    new Ir.PlayerDoes(
                        new Ir.Reference("#1", "that player", "opponent"),
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player", "opponent")))))),
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player", "opponent"))))))),
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player", "opponent"))))),
                    new Ir.Repeat(),
                    new Ir.PlayerDoes(
                        new Ir.Reference("#1", "that player", "opponent"),
                        Steps(
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], [new("AmongExiledWithThisByThem", Vocabulary: "FromAmongCards")])),
                                new("Hand")),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], [FromAmongCards.AmongExiledWithThis])),
                                new("Graveyard"))))))]);
}
