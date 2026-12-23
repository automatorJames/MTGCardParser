namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Flaming Gambit, held whole with what it means.</summary>
/// <exampledoc>Flaming Gambit</exampledoc>
[WholeLine]
public class FlamingGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage to target player or planeswalker. that player or that planeswalker's controller may choose a creature they control and have ", Nib.This, " deal that damage to it instead"];

    // The player (or the planeswalker's controller) may choose a creature they control to take the X damage instead.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseCards(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "that player or that planeswalker")),
                1,
                new(
                    [CardType.Creature],
                    Controller: new(
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.Reference("#2", "that player or that planeswalker")))),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        Controller: new(
                            new Ir.PlayerSelector(
                                Ir.PlayerKind.ControllerOf,
                                new Ir.Reference("#2", "that player or that planeswalker"))))),
                true),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference(null, "it", "creature"), [CardType.Creature]),
                new Ir.DealDamage(ThisCard, [new(new Ir.Variable("X"), new Ir.Reference(null, "it", "creature"))]),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.Variable("X"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([PlayerIdentity.Player, CardType.Planeswalker]),
                                Binding: "#2"))]))));
}
