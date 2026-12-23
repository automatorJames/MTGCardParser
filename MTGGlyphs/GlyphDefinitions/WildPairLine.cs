namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wild Pair, held whole with what it means.</summary>
/// <exampledoc>Wild Pair</exampledoc>
[WholeLine]
public class WildPairLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature enters, if you cast it from your hand, you may search your library for a creature card with the same total power and toughness, put it onto the battlefield, then shuffle"];

    // 'same total power and toughness' as a shared TotalPowerAndToughness characteristic.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.SharesCharacteristic("TotalPowerAndToughness", new Ir.Reference("#1", "it", "creature"))],
                        Zone: new("Library")),
                    1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield")),
            Ending: new Ir.Shuffle(),
            Optional: true),
        new Ir.WasCast(new Ir.Reference("#1", "it", "creature"), You, new("Hand", You)));
}
