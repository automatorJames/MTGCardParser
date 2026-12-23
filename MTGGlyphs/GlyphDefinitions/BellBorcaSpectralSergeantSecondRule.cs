namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bell Borca, Spectral Sergeant, held whole with what it means.</summary>
/// <exampledoc>Bell Borca, Spectral Sergeant</exampledoc>
[Fallback]
public class BellBorcaSpectralSergeantSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["bell borca's power is equal to the greatest number noted for it this turn"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.SetStats(ThisCard, "Power", new Ir.Special("GreatestManaValueNotedThisTurn")));
}
