namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Liquid Fire, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Liquid Fire</exampledoc>
[Fallback]
public class LiquidFireRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals x damage to target creature and 5 minus x damage to that creature's controller, where x is the chosen number"];

    // The chosen number is read as X.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
                new(
                    new Ir.Adjusted(5, Adjustment: new Ir.Variable("X"), Minus: true),
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature's")))]));
}
