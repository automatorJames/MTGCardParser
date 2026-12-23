namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bell Borca, Spectral Sergeant, held whole with what it means.</summary>
/// <exampledoc>Bell Borca, Spectral Sergeant</exampledoc>
[Fallback]
public class BellBorcaSpectralSergeantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["note the mana value of each card as it's put into exile"];

    public Ir.IrNode Means => Nothing;
}
