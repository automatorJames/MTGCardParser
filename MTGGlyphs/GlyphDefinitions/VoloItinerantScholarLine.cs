namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Volo, Itinerant Scholar, held whole with what it means.</summary>
/// <exampledoc>Volo, Itinerant Scholar</exampledoc>
[WholeLine]
public class VoloItinerantScholarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a background"];

    // Commander only.
    public Ir.IrNode Means => Nothing;
}
