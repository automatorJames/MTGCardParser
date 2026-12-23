namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Multiple Choice, held whole with what it means.</summary>
/// <exampledoc>Multiple Choice</exampledoc>
[WholeLine]
public class MultipleChoiceSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if x is 2, you may choose a player. they return a creature they control to its owner's hand"];

    // Folded into the first line.
    public Ir.IrNode Means => Nothing;
}
