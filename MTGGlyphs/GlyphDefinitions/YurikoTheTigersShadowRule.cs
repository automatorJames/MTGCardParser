namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Yuriko, the Tiger's Shadow, held whole with what it means.</summary>
/// <exampledoc>Yuriko, the Tiger's Shadow</exampledoc>
[Fallback]
public class YurikoTheTigersShadowRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["commander ninjutsu {u}{b} ({u}{b}, return an unblocked attacker you control to hand: put this card onto the battlefield from your hand or the command zone tapped and attacking"];

    // Without a commander: read as "ninjutsu {u}{b}".
    public Ir.IrNode Means => new Ir.KeywordLine([new("Ninjutsu", Cost: new Ir.PayMana(["{u}", "{b}"]))]);
}
