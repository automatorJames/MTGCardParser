namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Medomai the Ageless, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Medomai the Ageless</exampledoc>
[Fallback]
public class MedomaiTheAgelessRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["medomai can't attack during extra turns"];

    // Attacking barred while the turn is an extra one.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["Attack"], If: new Ir.ItsAnExtraTurn()));
}
