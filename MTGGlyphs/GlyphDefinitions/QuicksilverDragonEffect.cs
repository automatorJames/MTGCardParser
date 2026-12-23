namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Quicksilver Dragon, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Quicksilver Dragon</exampledoc>
[Dependent]
public class QuicksilverDragonEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if target spell has only one target and that target is this creature, change that spell's target to another creature"];

    // Change the target of target spell targeting only this creature to another creature.
    public Ir.IrNode Means => new Ir.ChangeTargets(
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new([Ir.ObjectKind.Spell], With: [new Ir.Targeting(ThisCard, "OnlyASingle")]),
            Binding: "#1"),
        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])));
}
