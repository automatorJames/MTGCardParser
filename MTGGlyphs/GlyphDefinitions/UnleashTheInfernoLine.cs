namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Unleash the Inferno, held whole with what it means.</summary>
/// <exampledoc>Unleash the Inferno</exampledoc>
[WholeLine]
public class UnleashTheInfernoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 7 damage to target creature or planeswalker. when it deals excess damage this way, destroy target artifact or enchantment an opponent controls with mana value less than or equal to that amount of excess damage"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        7,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature, CardType.Planeswalker]),
                            Binding: "#1"))]),
            // The amount as an x, so that it is known when the target is chosen.
            new Ir.LetVariable(new Ir.WhenDone(
                You,
                new Ir.Destroy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Artifact, CardType.Enchantment],
                            Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.Variable("X"),
                                    Ir.Comparison.LessOrEqual)]),
                        Binding: "#2")),
                new Ir.CompareCount(new Ir.AmountThisWay("ExcessDamage"), Ir.Comparison.Greater, 0)), "X", new Ir.AmountThisWay("ExcessDamage"))));
}
