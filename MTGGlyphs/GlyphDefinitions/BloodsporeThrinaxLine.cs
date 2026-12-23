namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bloodspore Thrinax, held whole with what it means.</summary>
/// <exampledoc>Bloodspore Thrinax</exampledoc>
[WholeLine]
public class BloodsporeThrinaxLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each other creature you control enters with an additional x +1/+1 counters on it, where x is the number of +1/+1 counters on this creature"];

    // The grammar reads the where-x clause apart from the counters it counts.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], Controller: YouControl), Other: true),
            With: [
                new Ir.PutCounters(
                    null,
                    new(
                        "+1/+1",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Counter],
                                    [new("+1/+1", Vocabulary: "CounterKind")],
                                    With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                        true))]));
}
