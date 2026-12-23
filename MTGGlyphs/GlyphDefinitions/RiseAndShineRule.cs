namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rise and Shine, held whole with what it means.</summary>
/// <exampledoc>Rise and Shine</exampledoc>
[Fallback]
public class RiseAndShineRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put four +1/+1 counters on each artifact that became a creature this way"];

    // As Bring to Life.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.PutCounters(new Ir.Reference("#1", "it"), new("+1/+1", 4)));
}
