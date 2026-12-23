namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Abstract Performance, held whole with what it means.</summary>
/// <exampledoc>Abstract Performance</exampledoc>
[WholeLine]
public class AbstractPerformanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top four cards of your library in a face-down pile, then exile the top four cards of your library in a face-up pile. an opponent chooses one of those piles. put that pile into your graveyard. look at the cards in the other pile. you may cast a spell from among them without paying its mana cost. put the rest into your hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    4,
                    Binding: "#1"),
                Manner: "FaceDown"),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    4,
                    Binding: "#2")),
            new Ir.ChoiceOf(
                [
                    Steps(
                        new Ir.ChangeZone(new Ir.Reference("#1", "that pile"), new("Graveyard", You)),
                        new Ir.Optional(
                            new Ir.PlayCard(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        [Not(CardType.Land)],
                                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))])),
                                Free: true),
                            You),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "it"))],
                                    Zone: new("Exile"))),
                            new("Hand", You))),
                    Steps(
                        new Ir.ChangeZone(new Ir.Reference("#2", "that pile"), new("Graveyard", You)),
                        new Ir.Optional(
                            new Ir.PlayCard(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        [Not(CardType.Land)],
                                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))])),
                                Free: true),
                            You),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "it"))],
                                    Zone: new("Exile"))),
                            new("Hand", You)))],
                Chooser: Player(Ir.PlayerKind.AnyOpponent))));
}
