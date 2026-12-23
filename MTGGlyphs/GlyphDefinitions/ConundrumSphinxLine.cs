namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Conundrum Sphinx, held whole with what it means.</summary>
/// <exampledoc>Conundrum Sphinx</exampledoc>
[WholeLine]
public class ConundrumSphinxLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, each player chooses a card name. then each player reveals the top card of their library. if the card a player revealed has the name they chose, that player puts it into their hand. if it doesn't, that player puts it on the bottom of their library"];

    // Two players: you name a card and reveal your top card (to hand on a match, else to the bottom), then the opponent does.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.ChooseEffect(You, ["CardName"]),
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1)),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.Position.Top],
                            With: [new Ir.OfChosen("WithTheChosenName")],
                            Zone: new("Library", You))),
                    Ir.Comparison.GreaterOrEqual,
                    1),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1),
                    new("Hand", You)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1),
                    new("Library", You, "Bottom"))),
            new Ir.ChooseEffect(Player(Ir.PlayerKind.EachOpponent), ["CardName"]),
            new Ir.Reveal(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.EachOpponent))),
                    1)),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.Position.Top],
                            With: [new Ir.OfChosen("WithTheChosenName")],
                            Zone: new("Library", Player(Ir.PlayerKind.EachOpponent)))),
                    Ir.Comparison.GreaterOrEqual,
                    1),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.EachOpponent))),
                        1),
                    new("Hand", Player(Ir.PlayerKind.EachOpponent))),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.EachOpponent))),
                        1),
                    new("Library", Player(Ir.PlayerKind.EachOpponent), "Bottom")))));
}
