namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Djinn of Infinite Deceits, held whole with what it means.</summary>
/// <exampledoc>Djinn of Infinite Deceits</exampledoc>
[Fallback]
public class DjinnOfInfiniteDeceitsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you can't activate this ability during combat"];

    // "you can't activate this ability during combat" as an activation condition that it isn't the combat phase.
    public Ir.IrNode Means => new Ir.ActivationLimits([new("If", If: new Ir.ItsPhase(new("CombatPhase"), true))]);
}
