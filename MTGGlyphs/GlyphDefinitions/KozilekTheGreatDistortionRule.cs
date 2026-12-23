namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Kozilek, the Great Distortion, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Kozilek, the Great Distortion</exampledoc>
[Fallback]
public class KozilekTheGreatDistortionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["discard a card with mana value x: counter target spell with mana value x"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.Discard(
                    You,
                    1,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)])))],
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)]))));
}
