namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Infinite Reflection, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Infinite Reflection</exampledoc>
[Fallback]
public class InfiniteReflectionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this aura enters attached to a creature, each other nontoken creature you control becomes a copy of that creature"];

    // 'attached to a creature' is implied by the aura entering attached.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.BecomeCopy(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [Not(TokenWord.Token)], YouControl), Other: true),
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
            "Becomes"));
}
