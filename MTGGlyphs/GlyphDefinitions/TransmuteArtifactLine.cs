namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Transmute Artifact, held whole with what it means.</summary>
/// <exampledoc>Transmute Artifact</exampledoc>
[WholeLine]
public class TransmuteArtifactLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice an artifact. if you do, search your library for an artifact card. if that card's mana value is less than or equal to the sacrificed artifact's mana value, put it onto the battlefield. if it's greater, you may pay {x}, where x is the difference. if you do, put it onto the battlefield. if you don't, put it into its owner's graveyard. then shuffle"];

    // Trade an artifact for one from your library, paying the mana value difference if it's bigger.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(Qualifiers: [CardType.Artifact], Zone: new("Library")),
                            1,
                            Binding: "#5")],
                    Placement: new Ir.Conditional(
                        new Ir.CompareCount(
                            new Ir.CharacteristicOf(new Ir.Reference("#5", "that card"), "ManaValue"),
                            Ir.Comparison.LessOrEqual,
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "the sacrificed artifact"), "ManaValue")),
                        new Ir.ChangeZone(new Ir.Reference("#5", "that card"), new("Battlefield")),
                        Steps(
                            new Ir.LetVariable(
                                new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{x}"]), You), You),
                                "X",
                                new Ir.Arithmetic(
                                    new Ir.CharacteristicOf(new Ir.Reference("#5", "that card"), "ManaValue"),
                                    "-",
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "the sacrificed artifact"), "ManaValue"))),
                            new Ir.Conditional(
                                new Ir.OutcomeCondition(You, "Did"),
                                new Ir.ChangeZone(new Ir.Reference("#5", "that card"), new("Battlefield")),
                                new Ir.ChangeZone(
                                    new Ir.Reference("#5", "that card"),
                                    new(
                                        "Graveyard",
                                        new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#5", "that card"))))))),
                    Ending: new Ir.Shuffle(You)))));
}
