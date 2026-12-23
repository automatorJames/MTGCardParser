namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Diabolic Servitude, held whole with what it means.</summary>
/// <exampledoc>Diabolic Servitude</exampledoc>
[WholeLine]
public class DiabolicServitudeSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment leaves the battlefield, exile the creature put onto the battlefield with this enchantment"];

    // Folded into the enters trigger as a delayed trigger about the creature.
    public Ir.IrNode Means => Nothing;
}
