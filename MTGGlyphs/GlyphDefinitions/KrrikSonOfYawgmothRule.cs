namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of K'rrik, Son of Yawgmoth, held whole with what it means.</summary>
/// <exampledoc>K'rrik, Son of Yawgmoth</exampledoc>
[Fallback]
public class KrrikSonOfYawgmothRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each {b} in a cost, you may pay 2 life rather than pay that mana"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PayLifeForMana("Black"));
}
