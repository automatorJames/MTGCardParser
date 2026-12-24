namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Meddle, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Meddle</exampledoc>
[Fallback]
public class MeddleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if target spell has only one target and that target is a creature, change that spell's target to another creature"];

    // Any spell may be the target; its target is changed only if it's a single creature.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1")]),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.Reference("#1", "that spell"),
                    [Ir.ObjectKind.Spell],
                    Qualified: new(With: [new Ir.Targeting(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])), "OnlyASingle")])),
                new Ir.ChangeTargets(
                    new Ir.Reference("#1", "that spell"),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))))));
}
