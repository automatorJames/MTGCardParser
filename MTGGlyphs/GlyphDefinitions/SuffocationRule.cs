namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Suffocation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Suffocation</exampledoc>
[Fallback]
public class SuffocationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["cast this spell only if you were dealt damage this turn by a red instant or sorcery spell"];

    // Castable only after a red instant or sorcery dealt you damage this turn.
    public Ir.IrNode Means => new Ir.ActivationLimits(
        [
            new(
                "If",
                If: new Ir.CompareCount(
                    new Ir.DamageOrLifeTotal(
                        "Damage",
                        "Dealt",
                        You,
                        "ThisTurn",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Spell],
                                [ManaColor.Red],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))),
                    Ir.Comparison.GreaterOrEqual,
                    1))],
        true);
}
