namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aetheric Amplifier, held whole with what it means.</summary>
/// <exampledoc>Aetheric Amplifier</exampledoc>
[Fallback]
public class AethericAmplifierRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• double the number of each kind of counter you have"];

    // Each kind of counter you have.
    public Ir.IrNode Means => new Ir.Mode(new Ir.DoubleCounters(null, You, true));
}
