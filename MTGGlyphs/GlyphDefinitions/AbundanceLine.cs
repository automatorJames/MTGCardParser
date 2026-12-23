namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Abundance, held whole with what it means.</summary>
/// <exampledoc>Abundance</exampledoc>
[WholeLine]
public class AbundanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would draw a card, you may instead choose land or nonland and reveal cards from the top of your library until you reveal a card of the chosen kind. put that card into your hand and put all other cards revealed this way on the bottom of your library in any order"];

    // A draw replacement (Game.ReplaceDraw): if its controller takes it up, the choice of land or nonland is between the two reveals; the card of that kind goes to hand, the rest to the bottom.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.Draw(You, 1)),
            new Ir.Optional(
                new Ir.ChoiceOf(
                    [
                        Steps(
                            new Ir.RevealUntil(
                                You,
                                "Reveal",
                                new("Library", You),
                                new Ir.PlayerAction(
                                    You,
                                    "Reveal",
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Land])))),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [CardType.Land])),
                                new("Hand", You)),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                                new("Library", You, "Bottom", "AnyOrder"))),
                        Steps(
                            new Ir.RevealUntil(
                                You,
                                "Reveal",
                                new("Library", You),
                                new Ir.PlayerAction(
                                    You,
                                    "Reveal",
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])))),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                                new("Hand", You)),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                                new("Library", You, "Bottom", "AnyOrder")))]),
                You)));
}
