namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Cryptic Spires, held whole with what it means.</summary>
/// <exampledoc>Cryptic Spires</exampledoc>
[Fallback]
public class CrypticSpiresRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as you create your deck, circle two of the colors below"];

    // Chosen as the game starts, the same for each copy.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CirclesColors(2));
}
