namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Book of Vile Darkness, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Book of Vile Darkness</exampledoc>
[Fallback]
public class TheBookOfVileDarknessRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, exile", Nib.This, "and artifacts you control named eye of vecna and hand of vecna: create vecna, a legendary 8/8 black zombie god creature token with indestructible and all triggered abilities of the exiled cards"];

    // Exile the three; Vecna, 8/8 indestructible, with the exiled cards' triggered abilities.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Exile(
                    new Ir.Union(
                        [
                            ThisCard,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Artifact], Controller: YouControl, With: [new Ir.Named("Eye of Vecna")]),
                                1),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Artifact], Controller: YouControl, With: [new Ir.Named("Hand of Vecna")]),
                                1)])))],
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Zombie", "God"],
                ["Black"],
                8,
                8,
                "Vecna",
                [new("Indestructible")],
                [
                    new Ir.StaticAbility(
                        new Ir.GainAbilitiesOf(
                            ThisCard,
                            new Ir.Union(
                                [
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            Controller: new(You, "Own"),
                                            With: [new Ir.Named("The Book of Vile Darkness")],
                                            Zone: new("Exile"))),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            Controller: new(You, "Own"),
                                            With: [new Ir.Named("Eye of Vecna")],
                                            Zone: new("Exile"))),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            Controller: new(You, "Own"),
                                            With: [new Ir.Named("Hand of Vecna")],
                                            Zone: new("Exile")))],
                                Ir.Connective.Or),
                            "Triggered"))],
                Legendary: true),
            1));
}
