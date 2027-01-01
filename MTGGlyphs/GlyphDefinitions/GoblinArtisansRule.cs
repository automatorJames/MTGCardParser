namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Goblin Artisans, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Goblin Artisans</exampledoc>
[Fallback]
public class GoblinArtisansRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you lose the flip, counter target artifact spell you control that isn't the target of an ability from another creature named", Nib.This];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.OutcomeCondition(You, "LostFlip"),
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell],
                    [CardType.Artifact],
                    YouControl,
                    [
                        new Ir.TargetedBy(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.Named("Goblin Artisans")]), Other: true),
                            "Ability",
                            Negated: true)]),
                Binding: "#1")));
}
