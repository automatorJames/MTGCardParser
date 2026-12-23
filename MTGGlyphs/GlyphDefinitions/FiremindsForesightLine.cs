namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Firemind's Foresight, held whole with what it means.</summary>
/// <exampledoc>Firemind's Foresight</exampledoc>
[WholeLine]
public class FiremindsForesightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for an instant card with mana value 3, reveal it, and put it into your hand. then repeat this process for instant cards with mana values 2 and 1. then shuffle"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Instant],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.Equal)],
                            Zone: new("Library")),
                        1)],
                true,
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Hand", You))),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Instant],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 2, Ir.Comparison.Equal)],
                            Zone: new("Library")),
                        1)],
                true,
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Hand", You))),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Instant],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 1, Ir.Comparison.Equal)],
                            Zone: new("Library")),
                        1)],
                true,
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Hand", You)),
                new Ir.Shuffle())));
}
