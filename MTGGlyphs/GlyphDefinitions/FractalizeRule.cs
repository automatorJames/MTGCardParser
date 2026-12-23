namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fractalize, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fractalize</exampledoc>
[Fallback]
public class FractalizeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, target creature becomes a green and blue fractal with base power and toughness each equal to x plus 1"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Animate(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
            Colors: ["Green", "Blue"],
            Subtypes: ["Fractal"],
            BaseStats: new(new Ir.Adjusted(new Ir.Variable("X"), Adjustment: 1), new Ir.Adjusted(new Ir.Variable("X"), Adjustment: 1)),
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
