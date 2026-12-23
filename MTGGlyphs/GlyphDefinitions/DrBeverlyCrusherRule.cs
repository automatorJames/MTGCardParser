namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dr. Beverly Crusher, held whole with what it means.</summary>
/// <exampledoc>Dr. Beverly Crusher</exampledoc>
[Fallback]
public class DrBeverlyCrusherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["crusher"];

    public Ir.IrNode Means => Nothing;
}
