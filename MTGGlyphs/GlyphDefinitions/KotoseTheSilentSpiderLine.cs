namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kotose, the Silent Spider, held whole with what it means.</summary>
/// <exampledoc>Kotose, the Silent Spider</exampledoc>
[WholeLine]
public class KotoseTheSilentSpiderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when kotose enters, exile target card other than a basic land card from an opponent's graveyard. search that player's graveyard, hand, and library for any number of cards with the same name as that card and exile them. then that player shuffles. for as long as you control kotose, you may play one of the exiled cards, and you may spend mana as though it were mana of any color to cast it"];

    // Exile a card and its namesakes from an opponent; play one of them while you control this, with any mana.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(Supertype.Basic), Not(CardType.Land)],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1")),
            new Ir.SearchLibrary(
                new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "that card")),
                "GraveyardHandAndLibrary",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that card"))],
                            Zone: new("Library")),
                        new Ir.Special("AnyNumber"))],
                Ending: new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])))),
            new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "that card"))),
            new Ir.Optional(
                Steps(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.Among,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [Ir.ObjectKind.Card],
                                                With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                                                Zone: new("Exile"))))]),
                            1),
                        Duration: new Ir.While(new Ir.Controls(You, ThisCard))),
                    new Ir.SpendManaAsThough(
                        You,
                        AsThough: "Color",
                        For: [
                            new(
                                "Cast",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                                        Zone: new("Exile"))))])),
                You)));
}
