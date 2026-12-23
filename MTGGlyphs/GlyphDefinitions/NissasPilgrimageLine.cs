namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nissa's Pilgrimage, held whole with what it means.</summary>
/// <exampledoc>Nissa's Pilgrimage</exampledoc>
[WholeLine]
public class NissasPilgrimageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for up to two basic forest cards, reveal those cards, and put one onto the battlefield tapped and the rest into your hand. then shuffle"];

    // Spell mastery changes a number in the line before it: that line is the condition's two versions, and the spell mastery line is nothing of its own.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.CountCondition(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery], Ir.Connective.AndOr)],
                                Zone: new("Graveyard", You))),
                        Ir.Comparison.GreaterOrEqual,
                        2),
                    Steps(
                        new Ir.SearchLibrary(
                            You,
                            "Library",
                            [
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Count,
                                    new(Qualifiers: [Supertype.Basic, CreatureType.Forest], Zone: new("Library")),
                                    3,
                                    true)]),
                        new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile]), 1),
                            new("Battlefield"),
                            true),
                        new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Hand", You))),
                    Steps(
                        new Ir.SearchLibrary(
                            You,
                            "Library",
                            [
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Count,
                                    new(Qualifiers: [Supertype.Basic, CreatureType.Forest], Zone: new("Library")),
                                    2,
                                    true)]),
                        new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile]), 1),
                            new("Battlefield"),
                            true),
                        new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Hand", You))))),
            new Ir.SpellAbility(new Ir.Shuffle(You))]);
}
