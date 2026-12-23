namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Slippery Bogbonder, held whole with what it means.</summary>
/// <exampledoc>Slippery Bogbonder</exampledoc>
[WholeLine]
public class SlipperyBogbonderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, put a hexproof counter on target creature. then move any number of counters from among creatures you control onto that creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                new("hexproof", 1)),
            new Ir.MoveCounters(
                new(null, new Ir.Special("AnyNumber")),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                new Ir.Reference("#1", "that creature"))));
}
