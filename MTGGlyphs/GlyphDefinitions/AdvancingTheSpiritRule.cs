namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Advancing the Spirit, held whole with what it means.</summary>
/// <exampledoc>Advancing the Spirit</exampledoc>
[Fallback]
public class AdvancingTheSpiritRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may pay {0} rather than pay the power-up cost of the first power-up ability you activate during each of your turns"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.AlternativeCostOffer(new(new Ir.PayMana(["{0}"]), "PowerUp")),
        new Ir.ItsPhase(new("Turn", Whose: You)));
}
