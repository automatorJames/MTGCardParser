namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Hunger Tide Rises, held whole with what it means.</summary>
/// <exampledoc>The Hunger Tide Rises</exampledoc>
[WholeLine]
public class TheHungerTideRisesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iv — sacrifice any number of creatures. search your library and/or graveyard for a creature card with mana value less than or equal to the number of creatures sacrificed this way and put it onto the battlefield. if you search your library this way, shuffle"];

    // As Finale of Devastation.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [4],
        Steps(
            new Ir.Sacrifice(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), new Ir.Special("AnyNumber"))),
            new Ir.SearchLibrary(
                You,
                "LibraryAndOrGraveyard",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            Qualifiers: [CardType.Creature],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Those,
                                            new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay]))),
                                    Ir.Comparison.LessOrEqual)],
                            Zone: new("Library")),
                        1)]),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Battlefield")),
            new Ir.Conditional(new Ir.Happened(new Ir.PlayerAction(You, "SearchedLibrary"), "ThisWay"), new Ir.Shuffle(You))));
}
