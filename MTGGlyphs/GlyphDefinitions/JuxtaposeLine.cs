namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Juxtapose, held whole with what it means.</summary>
/// <exampledoc>Juxtapose</exampledoc>
[WholeLine]
public class JuxtaposeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you and target player exchange control of the creature you each control with the greatest mana value. then exchange control of artifacts the same way. if two or more permanents a player controls are tied for greatest, their controller chooses one of them"];

    // Each player's greatest-mana-value creature, the tie broken by its controller, exchanged (nothing where either has none or both are one player's); then, as things now stand, their greatest artifacts the same way. The tie sentence is folded into the choices.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: YouControl, With: [new Ir.HasExtreme("ManaValue", "Greatest")]),
                        1,
                        Binding: "#2")]),
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Creature],
                            Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1")),
                            With: [new Ir.HasExtreme("ManaValue", "Greatest")]),
                        1,
                        Binding: "#3")]),
            new Ir.ExchangeControl([new Ir.Reference("#2", "the creature"), new Ir.Reference("#3", "the creature")]),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Artifact], Controller: YouControl, With: [new Ir.HasExtreme("ManaValue", "Greatest")]),
                        1,
                        Binding: "#4")]),
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Artifact],
                            Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1")),
                            With: [new Ir.HasExtreme("ManaValue", "Greatest")]),
                        1,
                        Binding: "#5")]),
            new Ir.ExchangeControl([new Ir.Reference("#4", "the artifact"), new Ir.Reference("#5", "the artifact")])));
}
