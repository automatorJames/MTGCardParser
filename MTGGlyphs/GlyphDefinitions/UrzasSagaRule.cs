namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Urza's Saga, held whole with what it means.</summary>
/// <exampledoc>Urza's Saga</exampledoc>
[Fallback]
public class UrzasSagaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — search your library for an artifact card with mana cost {0} or {1}, put it onto the battlefield, then shuffle"];

    // Mana cost {0} or {1} read as a nonland artifact of mana value 1 or less with no colored mana symbol (batch 1033: Sewer-veillance Cam, {U}, was found; no {x} in it, and a mana cost there).
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        Qualifiers: [Not(CardType.Land), CardType.Artifact],
                        With: [
                            new Ir.CharacteristicBound(["ManaValue"], 1, Ir.Comparison.LessOrEqual),
                            new Ir.CharacteristicBound(["ColoredManaSymbols"], 0, Ir.Comparison.LessOrEqual),
                            new Ir.CharacteristicBound(["XSymbols"], 0, Ir.Comparison.LessOrEqual),
                            new Ir.CharacteristicBound(["ManaCosts"], 1, Ir.Comparison.GreaterOrEqual)],
                        Zone: new("Library")),
                    1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield")),
            Ending: new Ir.Shuffle()));
}
