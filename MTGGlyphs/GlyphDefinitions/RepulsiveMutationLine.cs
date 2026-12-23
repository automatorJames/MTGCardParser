namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Repulsive Mutation, held whole with what it means.</summary>
/// <exampledoc>Repulsive Mutation</exampledoc>
[WholeLine]
public class RepulsiveMutationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put x +1/+1 counters on target creature you control. then counter up to one target spell unless its controller pays mana equal to the greatest power among creatures you control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                new("+1/+1", new Ir.Variable("X"))),
            new Ir.LetVariable(
                new Ir.UnlessPaid(
                    new Ir.CounterSpell(
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), 1, true, Binding: "#2")),
                    new(new Ir.PayMana(["{x}"]))),
                "X",
                new Ir.Extreme(
                    "Power",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))))));
}
