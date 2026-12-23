namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rose Tyler, held whole with what it means.</summary>
/// <exampledoc>Rose Tyler</exampledoc>
[Fallback]
public class RoseTylerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["bad wolf — whenever ", Nib.This, " attacks, put a time counter on it for each suspended card you own and each other permanent you control with a time counter on it"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "bad wolf",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["Attacks"]),
            new Ir.PutCounters(
                ThisCard,
                new(
                    "time",
                    new Ir.Arithmetic(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], Controller: new(You, "Own"), Zone: new("Exile", State: "Suspended")))),
                        "Plus",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Permanent], Controller: YouControl, With: [new Ir.WithCounters(new("time", 1))]),
                                Other: true)))))));
}
