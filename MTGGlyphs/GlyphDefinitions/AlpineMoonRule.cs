namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Alpine Moon, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Alpine Moon</exampledoc>
[Fallback]
public class AlpineMoonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["lands your opponents control with the chosen name lose all land types and abilities, and they gain \"{t}: add one mana of any color"];

    // Removes all land types (TypeChange.AllLandTypes), removes all abilities, and grants {T}: Add one mana of any color.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.BecomesAspect(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Land],
                            Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                            With: [new Ir.OfChosen("WithTheChosenName")])),
                    [new("AllLandTypes", "TypeDesignation")],
                    Negated: true)),
            new Ir.StaticAbility(
                new Ir.LoseAllAbilities(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Land],
                            Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                            With: [new Ir.OfChosen("WithTheChosenName")])))),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Land],
                            Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                            With: [new Ir.OfChosen("WithTheChosenName")])),
                    new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))))]);
}
