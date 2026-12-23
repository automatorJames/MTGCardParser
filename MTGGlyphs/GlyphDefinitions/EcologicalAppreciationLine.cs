namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ecological Appreciation, held whole with what it means.</summary>
/// <exampledoc>Ecological Appreciation</exampledoc>
[WholeLine]
public class EcologicalAppreciationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library and graveyard for up to four creature cards with different names that each have mana value x or less and reveal them. an opponent chooses two of those cards. shuffle the chosen cards into your library and put the rest onto the battlefield. exile ", Nib.This];

    // Literals EcologicalAppreciationRule, EcologicalAppreciationRule2; the different-names requirement is not enforced.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SearchLibrary(
                You,
                "LibraryAndGraveyard",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.Distinct("Name"),
                                new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)],
                            Zone: new("Library")),
                        4,
                        true)],
                true,
                Steps(
                    new Ir.ChooseEffect(
                        Player(Ir.PlayerKind.AnyOpponent),
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    With: [
                                        new Ir.Related(
                                            Ir.Relation.Among,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Those,
                                                new([Ir.ObjectKind.Card], [Ir.Provenance.Found])))]),
                                2)]),
                    new Ir.ShuffleInto(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                        new("Library", You)),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Battlefield"))),
                new Ir.Shuffle()),
            new Ir.Exile(ThisCard)));
}
