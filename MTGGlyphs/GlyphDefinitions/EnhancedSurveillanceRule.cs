namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Enhanced Surveillance, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Enhanced Surveillance</exampledoc>
[Fallback]
public class EnhancedSurveillanceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may look at an additional two cards each time you surveil"];

    // Two more cards each time; looking at fewer is the player's to decline as they place them.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.KeywordActionBonus("Surveil", 2));
}
