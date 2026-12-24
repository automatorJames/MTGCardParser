namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Airtight Alibi, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Airtight Alibi</exampledoc>
[Fallback]
public class AirtightAlibiRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature gets +2/+2 and can't become suspected"];

    // Two standing rules about the creature it enchants.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])), 2, 2)),
            new Ir.StaticAbility(new Ir.CombatRestriction(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])), ["BecomeSuspected"]))]);
}
