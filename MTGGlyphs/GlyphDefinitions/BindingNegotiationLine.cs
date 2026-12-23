namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Binding Negotiation, held whole with what it means.</summary>
/// <exampledoc>Binding Negotiation</exampledoc>
[WholeLine]
public class BindingNegotiationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent reveals their hand. you may choose a nonland card from it. if you do, they discard it. otherwise, you may put a face-up exiled card they own into their graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.Optional(
                new Ir.ChooseCards(
                    You,
                    1,
                    new([Ir.ObjectKind.Card], [Not(CardType.Land)]),
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Discard(
                    Player(Ir.PlayerKind.ThatPlayer),
                    1,
                    new(With: [new Ir.Related(Ir.Relation.Is, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))])),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [new("FaceUp", Vocabulary: "CardState")],
                                new(Player(Ir.PlayerKind.ThatPlayer), "Own"),
                                Zone: new("Exile")),
                            1),
                        new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                    You))));
}
