namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Immard, the Stormcleaver, held whole with what it means.</summary>
/// <exampledoc>Immard, the Stormcleaver</exampledoc>
[WholeLine]
public class ImmardTheStormcleaverLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " enters or attacks, put a charge counter on it or remove one from it. when you remove a counter this way, choose one —"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "Attacks"]),
        Steps(
            new Ir.Optional(new Ir.RemoveCounters(ThisCard, new("charge", 1)), You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "DidNot"), new Ir.PutCounters(ThisCard, new("charge", 1))),
            new Ir.WhenDone(You, new Ir.ChooseModes("One"))));
}
