namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Celestial Reunion, held whole with what it means.</summary>
/// <exampledoc>Celestial Reunion</exampledoc>
[WholeLine]
public class CelestialReunionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for a creature card with mana value x or less, reveal it, put it into your hand, then shuffle. if this spell's additional cost was paid and the revealed card is the chosen type, put that card onto the battlefield instead of putting it into your hand"];

    // The found card onto the battlefield instead when the cost was paid and it's the chosen type.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        Qualifiers: [CardType.Creature],
                        With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)],
                        Zone: new("Library")),
                    1)],
            true,
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.WasCastWith(ThisCard, "AdditionalCost"),
                        new Ir.IsKind(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            [Ir.ObjectKind.Card],
                            Qualified: new(With: [new Ir.OfChosen("OfTheChosenType")]))]),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Battlefield")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Hand"))),
            new Ir.Shuffle()));
}
