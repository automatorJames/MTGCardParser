namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Black Panther, Wakandan King, held whole with what it means.</summary>
/// <exampledoc>Black Panther, Wakandan King</exampledoc>
[WholeLine]
public class BlackPantherWakandanKingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["mine vibranium — {3}: move all +1/+1 counters from target land you control onto target creature. if one or more +1/+1 counters are moved this way, you gain that much life and draw a card"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "mine vibranium",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{3}"])],
            new Ir.LetVariable(
                Steps(
                    new Ir.MoveCounters(
                        new("+1/+1", new Ir.Special("All")),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land], Controller: YouControl), Binding: "#1"),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2")),
                    new Ir.Conditional(
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 1),
                        Steps(new Ir.GainLife(You, new Ir.Variable("X")), new Ir.Draw(You, 1)))),
                "X",
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Counter],
                            [new("+1/+1", Vocabulary: "CounterKind")],
                            With: [new Ir.Related(Ir.Relation.On, new Ir.Reference("#1", "that land"))]))))));
}
