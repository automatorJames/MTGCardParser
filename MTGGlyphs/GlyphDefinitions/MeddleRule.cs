namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Meddle, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Meddle</exampledoc>
[Fallback]
public class MeddleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if target spell has only one target and that target is a creature, change that spell's target to another creature"];

    // Change the target of target spell with a single creature target to another creature.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeTargets(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [new Ir.Targeting(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])), "OnlyASingle")]),
                Binding: "#1"),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))));
}
