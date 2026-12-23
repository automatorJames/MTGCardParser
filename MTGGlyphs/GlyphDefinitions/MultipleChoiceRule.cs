namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Multiple Choice, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Multiple Choice</exampledoc>
[Fallback]
public class MultipleChoiceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if x is 4 or more, do all of the above"];

    // Folded into the first line.
    public Ir.IrNode Means => Nothing;
}
