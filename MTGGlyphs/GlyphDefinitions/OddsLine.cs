namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Odds, held whole with what it means.</summary>
/// <exampledoc>Odds // Ends</exampledoc>
[WholeLine]
public class OddsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flip a coin. if it comes up heads, counter target instant or sorcery spell. if it comes up tails, copy that spell and you may choose new targets for the copy"];

    // Literals OddsRule, OddsRule2; heads written as winning the flip.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                new Ir.CounterSpell(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                        Binding: "#1")),
                new Ir.CopySpell(new Ir.Reference("#1", "that spell"), NewTargets: true))));
}
