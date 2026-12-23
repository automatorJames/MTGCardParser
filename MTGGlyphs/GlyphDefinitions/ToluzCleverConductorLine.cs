namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Toluz, Clever Conductor, held whole with what it means.</summary>
/// <exampledoc>Toluz, Clever Conductor</exampledoc>
[WholeLine]
public class ToluzCleverConductorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you discard one or more cards, exile them from your graveyard"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(new Ir.Discard(You, new Ir.Special("OneOrMore"))),
        new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))));
}
