namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The War Doctor, held whole with what it means.</summary>
/// <exampledoc>The War Doctor</exampledoc>
[Fallback]
public class TheWarDoctorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more other permanents phase out and whenever one or more other cards are put into exile from anywhere, put a time counter on ", Nib.This];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.EffectEvent(
                    new Ir.Phasing(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CardType.Permanent]),
                            new Ir.Special("OneOrMore"),
                            Other: true),
                        "Out")),
                new Ir.PutCounters(ThisCard, new("time", 1))),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card]),
                        new Ir.Special("OneOrMore"),
                        Other: true),
                    ["PutIntoExile"]),
                new Ir.PutCounters(ThisCard, new("time", 1)))]);
}
