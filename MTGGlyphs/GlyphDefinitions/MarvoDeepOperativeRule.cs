namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Marvo, Deep Operative, held whole with what it means.</summary>
/// <exampledoc>Marvo, Deep Operative</exampledoc>
[Fallback]
public class MarvoDeepOperativeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever marvo attacks, clash with defending player"];

    // The defending player is the one opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["Attacks"]), new Ir.KeywordAction([new("Clash")]));
}
