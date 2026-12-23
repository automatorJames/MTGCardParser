namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Psychic Rebuttal, held whole with what it means.</summary>
/// <exampledoc>Psychic Rebuttal</exampledoc>
[WholeLine]
public class PsychicRebuttalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target instant or sorcery spell that targets you"];

    // Spell mastery: copy the spell (new targets allowed) before countering it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                            Zone: new("Graveyard", You))),
                    Ir.Comparison.GreaterOrEqual,
                    2),
                new Ir.Optional(
                    new Ir.CopySpell(new Ir.Reference("#1", "the spell countered this way", "spell"), NewTargets: true),
                    You)),
            new Ir.CounterSpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Spell],
                        With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.Targeting(You)]),
                    Binding: "#1"))));
}
