namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Divine Intervention, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Divine Intervention</exampledoc>
[Fallback]
public class DivineInterventionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you remove the last intervention counter from this enchantment, the game is a draw"];

    // Triggers on LastCounterRemoved and ends the game in a draw via GameOutcome(Draw).
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.NamedEvent("LastCounterRemoved"), new Ir.GameOutcome(null, "Draw"));
}
