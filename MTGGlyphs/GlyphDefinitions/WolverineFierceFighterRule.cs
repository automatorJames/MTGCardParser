namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wolverine, Fierce Fighter, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wolverine, Fierce Fighter</exampledoc>
[Fallback]
public class WolverineFierceFighterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if damage would be dealt to wolverine, instead that damage is dealt, but all other damage already dealt to him is healed"];

    // Damage dealt to it heals the damage it already had.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.HealedByNewDamage(ThisCard));
}
