namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ranar the Ever-Watchful, held whole with what it means.</summary>
/// <exampledoc>Ranar the Ever-Watchful</exampledoc>
[Fallback]
public class RanarTheEverWatchfulRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first card you foretell each turn costs {0} to foretell"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.AlternativeCostOffer(new(new Ir.PayMana(["{0}"]), "FirstForetelling")));
}
