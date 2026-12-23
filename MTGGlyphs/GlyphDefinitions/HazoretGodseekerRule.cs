namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hazoret, Godseeker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hazoret, Godseeker</exampledoc>
[Fallback]
public class HazoretGodseekerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["hazoret can't attack or block unless you have max speed"];

    // The restriction holds while its controller's speed is under 4 (HasMaxSpeed).
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["Attack", "Block"], If: new Ir.Not(new Ir.HasMaxSpeed())));
}
