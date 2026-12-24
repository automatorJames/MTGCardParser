namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cover of Winter, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cover of Winter</exampledoc>
/// <examplecapture>if a creature would deal combat damage to you and/or one or more creatures you control, prevent x of that damage, where x is the number of age counters on this enchantment</examplecapture>
[Fallback]
public class CoverOfWinterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a creature would deal combat damage to you and/or one or more creatures you control, prevent x of that damage, where x is the number of age counters on this enchantment"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.LetVariable(
            new Ir.Replacement(
                new Ir.WouldHappen(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])),
                    new Ir.DealDamage(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])),
                        [
                            new(
                                null,
                                new Ir.Union(
                                    [
                                        You,
                                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl))],
                                    Ir.Connective.AndOr))],
                        Kind: "Combat")),
                new Ir.PreventDamage(new Ir.Variable("X"))),
            "X",
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Counter],
                        [new("age", Vocabulary: "CounterKind")],
                        With: [new Ir.Related(Ir.Relation.On, ThisCard)])))));
}
