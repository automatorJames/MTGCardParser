namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Portent of Calamity, held whole with what it means.</summary>
/// <exampledoc>Portent of Calamity</exampledoc>
[WholeLine]
public class PortentOfCalamityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top x cards of your library. for each card type, you may exile a card of that type from among them. put the rest into your graveyard. you may cast a spell from among the exiled cards without paying its mana cost if you exiled four or more cards this way. then put the rest of the exiled cards into your hand"];

    // Reveal X, exile one per card type, rest to graveyard; four or more exiled lets one be cast free; the rest of them to hand.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    new Ir.Variable("X"),
                    Binding: "#1")),
            new Ir.ChooseCards(
                You,
                new Ir.Special("AnyNumber"),
                new(With: [new Ir.Distinct("EachCardType")]),
                new Ir.Reference("#1", "them"),
                true),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new(), Binding: "#2")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))],
                        Zone: new("Library", You))),
                new("Graveyard", You)),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.CountOf(new Ir.Reference("#2", "the exiled cards")), Ir.Comparison.GreaterOrEqual, 4),
                new Ir.Optional(
                    Steps(
                        new Ir.ChooseCards(
                            You,
                            1,
                            new(Qualifiers: [Not(CardType.Land)]),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "the exiled cards"))],
                                    Zone: new("Exile", You)))),
                        new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new()), Free: true)),
                    You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "the exiled cards"))],
                        Zone: new("Exile", You))),
                new("Hand", You))));
}
