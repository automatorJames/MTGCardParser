namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Deadly Cover-Up, held whole with what it means.</summary>
/// <exampledoc>Deadly Cover-Up</exampledoc>
[WholeLine]
public class DeadlyCoverUpLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all creatures. if evidence was collected, exile a card from an opponent's graveyard. then search its owner's graveyard, hand, and library for any number of cards with that name and exile them. that player shuffles, then draws a card for each card exiled from their hand this way"];

    // "That name" is the exiled card's; with no evidence collected there is none, and nothing is searched.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.ChoiceMade("EvidenceCollected"),
                Steps(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#2")),
                    new Ir.SearchLibrary(
                        new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#2", "its")),
                        "GraveyardHandAndLibrary",
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#2", "that card"))],
                                    Zone: new("Library")),
                                new Ir.Special("AnyNumber"))],
                        Ending: new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]))),
                        By: You),
                    new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#2", "that player"))),
                    new Ir.ForEachOf(
                        new Ir.Draw(new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#2", "that player")), 1),
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([Ir.ObjectKind.Card], [new("ExiledThisWay", Vocabulary: "AffectedThisWay")], Zone: new("Hand")))))))));
}
