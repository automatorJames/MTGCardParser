namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Guided Passage, held whole with what it means.</summary>
/// <exampledoc>Guided Passage</exampledoc>
[WholeLine]
public class GuidedPassageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the cards in your library. an opponent chooses from among them a creature card, a land card, and a noncreature, nonland card. you put the chosen cards into your hand. then shuffle"];

    // Literals GuidedPassageRule, GuidedPassageRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Library", You)), Binding: "#1")),
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.AnyOpponent),
                1,
                new([Ir.ObjectKind.Card], [CardType.Creature]),
                new Ir.Reference("#1", "them")),
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.AnyOpponent),
                1,
                new([Ir.ObjectKind.Card], [CardType.Land]),
                new Ir.Reference("#1", "them")),
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.AnyOpponent),
                1,
                new([Ir.ObjectKind.Card], [Not(CardType.Creature), Not(CardType.Land)]),
                new Ir.Reference("#1", "them")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
                new("Hand", You)),
            new Ir.Shuffle(You)));
}
