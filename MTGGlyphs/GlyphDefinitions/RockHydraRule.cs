namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rock Hydra, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rock Hydra</exampledoc>
/// <examplecapture>for each 1 damage that would be dealt to this creature, if it has a +1/+1 counter on it, remove a +1/+1 counter from it and prevent that 1 damage</examplecapture>
[Fallback]
public class RockHydraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each 1 damage that would be dealt to this creature, if it has a +1/+1 counter on it, remove a +1/+1 counter from it and prevent that 1 damage"];

    // For each 1 damage while it has a +1/+1 counter: prevent x of the damage, x the counters on it, and remove that many.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.LetVariable(
            new Ir.Replacement(
                new Ir.WouldHappen(null, new Ir.DealDamage(null, [new(null, ThisCard)])),
                Steps(
                    new Ir.PreventDamage(new Ir.Variable("X")),
                    new Ir.RemoveCounters(ThisCard, new("+1/+1", new Ir.Special("ThatMany"))))),
            "X",
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Counter],
                        [new("+1/+1", Vocabulary: "CounterKind")],
                        With: [new Ir.Related(Ir.Relation.On, ThisCard)])))));
}
