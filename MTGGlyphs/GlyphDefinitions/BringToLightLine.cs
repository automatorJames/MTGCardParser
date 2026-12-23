namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bring to Light, held whole with what it means.</summary>
/// <exampledoc>Bring to Light</exampledoc>
[WholeLine]
public class BringToLightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["converge — search your library for a creature, instant, or sorcery card with mana value less than or equal to the number of colors of mana spent to cast this spell, exile that card, then shuffle. you may cast that card without paying its mana cost"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Converge",
        new Ir.SpellAbility(
            Steps(
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.QualifierChoice([CardType.Creature, CardType.Instant, CardType.Sorcery]),
                                    new Ir.CharacteristicBound(
                                        ["ManaValue"],
                                        new Ir.DistinctCount(
                                            "Colors",
                                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.ManaSpent]))),
                                        Ir.Comparison.LessOrEqual)],
                                Zone: new("Library")),
                            1)],
                    Placement: new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]))),
                    Ending: new Ir.Shuffle()),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        Free: true),
                    You))));
}
