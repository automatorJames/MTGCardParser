namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tempt with Discovery, held whole with what it means.</summary>
/// <exampledoc>Tempt with Discovery</exampledoc>
[WholeLine]
public class TemptWithDiscoveryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tempting offer — search your library for a land card and put it onto the battlefield. each opponent may search their library for a land card and put it onto the battlefield. for each opponent who searches a library this way, search your library for a land card and put it onto the battlefield. then each player who searched a library this way shuffles"];

    // The opponent is each opponent.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "TemptingOffer",
        new Ir.SpellAbility(
            Steps(
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Qualifiers: [CardType.Land], Zone: new("Library")), 1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"))),
                new Ir.Optional(
                    new Ir.SearchLibrary(
                        Player(Ir.PlayerKind.ThatPlayer),
                        "Library",
                        [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Qualifiers: [CardType.Land], Zone: new("Library")), 1)],
                        Placement: new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            new("Battlefield"))),
                    Player(Ir.PlayerKind.EachOpponent)),
                new Ir.ForEachOf(
                    new Ir.SearchLibrary(
                        You,
                        "Library",
                        [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Qualifiers: [CardType.Land], Zone: new("Library")), 1)],
                        Placement: new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            new("Battlefield"))),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new(
                                [PlayerIdentity.Player],
                                [PlayerIdentity.Opponent],
                                With: [
                                    new Ir.Satisfying(
                                        new Ir.Happened(
                                            new Ir.PlayerAction(new Ir.Reference(null, "who"), "SearchedLibrary"),
                                            "ThisWay"))])))),
                new Ir.Shuffle(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new(
                            [PlayerIdentity.Player],
                            With: [
                                new Ir.Satisfying(
                                    new Ir.Happened(
                                        new Ir.PlayerAction(new Ir.Reference(null, "who"), "SearchedLibrary"),
                                        "ThisWay"))]))))));
}
