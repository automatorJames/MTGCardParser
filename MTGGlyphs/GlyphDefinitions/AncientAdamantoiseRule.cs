namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ancient Adamantoise, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ancient Adamantoise</exampledoc>
[Fallback]
public class AncientAdamantoiseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["damage isn't removed from this creature during cleanup steps"];

    // Marked damage isn't removed from this creature during cleanup steps.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["HaveDamageRemovedDuringCleanup"]));
}
