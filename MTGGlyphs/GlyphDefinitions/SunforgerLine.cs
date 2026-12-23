namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sunforger, held whole with what it means.</summary>
/// <exampledoc>Sunforger</exampledoc>
[WholeLine]
public class SunforgerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{r}{w}, unattach this equipment: search your library for a red or white instant card with mana value 4 or less and cast that card without paying its mana cost. then shuffle"];

    // The card found is cast free if able (it stays in the library otherwise), then the library is shuffled.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{r}", "{w}"]), new Ir.ActionCost(new Ir.Attach(ThisCard, null))],
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Instant],
                        With: [
                            new Ir.QualifierChoice([ManaColor.Red, ManaColor.White]),
                            new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.LessOrEqual)],
                        Zone: new("Library")),
                    1)],
            Placement: new Ir.PlayerDoes(
                You,
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    Free: true)),
            Ending: new Ir.Shuffle()));
}
