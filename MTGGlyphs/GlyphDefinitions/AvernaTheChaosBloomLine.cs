namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Averna, the Chaos Bloom, held whole with what it means.</summary>
/// <exampledoc>Averna, the Chaos Bloom</exampledoc>
[WholeLine]
public class AvernaTheChaosBloomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as you cascade, you may put a land card from among the exiled cards onto the battlefield tapped. (do this after the last card is exiled but before deciding whether to cast a nonland card"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CascadePutsALand(true));
}
