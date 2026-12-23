namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Diabolic Servitude, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Diabolic Servitude</exampledoc>
[Fallback]
public class DiabolicServitudeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the creature put onto the battlefield with this enchantment dies, exile it and return this enchantment to its owner's hand"];

    // Folded into the enters trigger as a delayed trigger about the creature.
    public Ir.IrNode Means => Nothing;
}
