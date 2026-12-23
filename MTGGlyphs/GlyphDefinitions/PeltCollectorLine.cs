namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Pelt Collector, held whole with what it means.</summary>
/// <exampledoc>Pelt Collector</exampledoc>
[WholeLine]
public class PeltCollectorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature you control enters or dies, if that creature's power is greater than this creature's, put a +1/+1 counter on this creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Other: true, Binding: "#1"),
            ["EntersTheBattlefield", "Dies"]),
        new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
        new Ir.CompareCount(
            new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature's"), "Power"),
            Ir.Comparison.Greater,
            new Ir.CharacteristicOf(ThisCard, "Power")));
}
