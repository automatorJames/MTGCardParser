namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dwarven Catapult, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dwarven Catapult</exampledoc>
[Fallback]
public class DwarvenCatapultRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals x damage divided evenly, rounded down, among all creatures target opponent controls"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Variable("X"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")))))],
            "EvenlyRoundedDown"));
}
