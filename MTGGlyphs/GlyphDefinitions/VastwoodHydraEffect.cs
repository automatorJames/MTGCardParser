namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Vastwood Hydra, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Vastwood Hydra</exampledoc>
/// <examplecapture>you may distribute a number of +1/+1 counters equal to the number of +1/+1 counters on this creature among any number of creatures you control</examplecapture>
[Dependent]
public class VastwoodHydraEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may distribute a number of +1/+1 counters equal to the number of +1/+1 counters on this creature among any number of creatures you control"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.DistributeCounters(
            new(
                "+1/+1",
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Counter],
                            [new("+1/+1", Vocabulary: "CounterKind")],
                            With: [new Ir.Related(Ir.Relation.On, ThisCard)])))),
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            "AnyNumber"),
        You);
}
