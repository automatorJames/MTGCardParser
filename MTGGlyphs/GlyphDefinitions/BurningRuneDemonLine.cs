namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Burning-Rune Demon, held whole with what it means.</summary>
/// <exampledoc>Burning-Rune Demon</exampledoc>
[WholeLine]
public class BurningRuneDemonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, you may search your library for exactly two cards not named ", Nib.This, " that have different names. if you do, reveal those cards. an opponent chooses one of them. put the chosen card into your hand and the other into your graveyard, then shuffle"];

    // May search for two differently named cards not named this; an opponent picks the one to your hand, the other to your graveyard.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(Ir.Distinction.NamedThis)],
                        With: [new Ir.Distinct("Name")],
                        Zone: new("Library")),
                    2,
                    Binding: "#1")],
            true,
            Steps(
                new Ir.ChooseCards(
                    Player(Ir.PlayerKind.AnyOpponent),
                    1,
                    new([Ir.ObjectKind.Card]),
                    new Ir.Reference("#1", "them")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
                    new("Hand", You)),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You))),
            new Ir.Shuffle(You),
            true));
}
