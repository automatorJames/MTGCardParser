namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Multiple Choice, held whole with what it means.</summary>
/// <exampledoc>Multiple Choice</exampledoc>
[WholeLine]
public class MultipleChoiceThirdLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if x is 3, create a 4/4 blue and red elemental creature token"];

    // Folded into the first line.
    public Ir.IrNode Means => Nothing;
}
