namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ral's Staticaster, held whole with what it means.</summary>
/// <exampledoc>Ral's Staticaster</exampledoc>
[WholeLine]
public class RalsStaticasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, if you control a ral planeswalker, this creature gets +1/+0 for each card in your hand until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Pump(
            ThisCard,
            1,
            0,
            Duration: new Ir.UntilPhase(new("EndOfTurn")),
            PerEach: new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))),
        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Planeswalker], [PlaneswalkerType.Ral]))));
}
