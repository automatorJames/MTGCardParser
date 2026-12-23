namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zethi, Arcane Blademaster, held whole with what it means.</summary>
/// <exampledoc>Zethi, Arcane Blademaster</exampledoc>
[WholeLine]
public class ZethiArcaneBlademasterSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever zethi attacks, copy each exiled card you own with a kick counter on it. you may cast the copies"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.CopySpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], With: [new Ir.WithCounters(new("kick", 1))], Zone: new("Exile", You)))),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy]))), You)));
}
