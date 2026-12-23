namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gruesome Menagerie, held whole with what it means.</summary>
/// <exampledoc>Gruesome Menagerie</exampledoc>
[WholeLine]
public class GruesomeMenagerieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a creature card with mana value 1 in your graveyard, then do the same for creature cards with mana value 2 and 3. return those cards to the battlefield"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseCards(
                You,
                1,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 1, Ir.Comparison.Equal)],
                    Zone: new("Graveyard", You)),
                null),
            new Ir.ChooseCards(
                You,
                1,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 2, Ir.Comparison.Equal)],
                    Zone: new("Graveyard", You)),
                null),
            new Ir.ChooseCards(
                You,
                1,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.Equal)],
                    Zone: new("Graveyard", You)),
                null),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
                new("Battlefield"))));
}
