namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Bound by Moonsilver, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Bound by Moonsilver</exampledoc>
[Fallback]
public class BoundByMoonsilverRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature can't attack, block, or transform"];

    // "or transform" is not expressed (the engine has no transform yet)
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    ["Attack", "Block"])),
            new Ir.StaticAbility(
                new Ir.CantTransform(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))))]);
}
