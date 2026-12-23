namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shape of the Wiitigo, held whole with what it means.</summary>
/// <exampledoc>Shape of the Wiitigo</exampledoc>
[WholeLine]
public class ShapeOfTheWiitigoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, put a +1/+1 counter on enchanted creature if it attacked or blocked since your last upkeep. otherwise, remove a +1/+1 counter from it"];

    // 'since your last upkeep' written as last turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Or(
                [
                    new Ir.Happened(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Attached,
                                new([CardType.Creature], [AttachedBy.Enchanted]),
                                Binding: "#1"),
                            ["Attacked"]),
                        "SinceYourLastUpkeep"),
                    new Ir.Happened(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Attached,
                                new([CardType.Creature], [AttachedBy.Enchanted]),
                                Binding: "#1"),
                            ["Blocked"]),
                        "SinceYourLastUpkeep")]),
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                new("+1/+1", 1)),
            new Ir.RemoveCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                new("+1/+1", 1))));
}
