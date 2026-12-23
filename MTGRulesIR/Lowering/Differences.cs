namespace MTGRulesIR.Lowering;

/// <summary>
/// "If the discovered card's mana value is less than 10, create a number of tapped treasure tokens equal to the difference" (Hit the Mother Lode):
/// how far apart the two things the condition compares are. Said out in full, as the engine only notes how far apart two hands were.
/// </summary>
static class Differences
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        [.. abilities.Select(x => NodeWalker.Nodes(x).Any(Said) ? (Ability)SelfReferenceRepair.Rewrite(x, Fix) : x)];

    static bool Said(IrNode node) => node is Special { Kind: nameof(SpecialAmount.TheDifference) };

    static IrNode Fix(IrNode node) => node switch
    {
        Conditional { Then: { } then } asked when Between(asked.If) is { } apart => asked with { Then = Put(then, apart) },
        TriggeredAbility { Effect: { } effect } asked when Between(asked.If) is { } apart => asked with { Effect = Put(effect, apart) },
        // "For each creature you control with power greater than that creature's base power, put a number of +1/+1 counters on that creature
        // equal to the difference" (Sovereign Okinec Ahau): its own two.
        ForEachOf { Count: CountOf { Of: ObjectSelector { Binding: { } each, Filter.With: [CharacteristicCompared { Other: Reference } than] } } } one =>
            one with { Effect = (Effect)SelfReferenceRepair.Rewrite(one.Effect, x => Said(x) ? new Arithmetic(new CharacteristicOf(new Reference(each, "that creature"), than.Characteristic), "Minus", new CharacteristicOf(new Reference(each, "that creature"), than.OtherCharacteristic))
                : x is Reference { Binding: null, Text: "that creature" } that ? that with { Binding = each } : x) },
        _ => node,
    };

    static Effect Put(Effect effect, Quantity apart) => (Effect)SelfReferenceRepair.Rewrite(effect, x => Said(x) ? apart : x);

    static Quantity Between(Condition asked) => asked switch
    {
        CompareCount { Count: { } one, Threshold: { } other } => new Arithmetic(Named(one), "Difference", Named(other)),
        HasCountersCondition { Negated: false, Other: null, Holder: PlayerSelector or Reference, Counters: { Count: { } wanted } counters } has =>
            new Arithmetic(wanted is Bound { Value: { } least } ? least : wanted, "Difference", new CountOf(new ObjectSelector(Quantifier.All,
                new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Counter), nameof(ObjectKind))], Qualifiers: [new Qualifier(counters.Kind, Vocabulary: "CounterKind")], With: [new Related(Relation.On, Named(has.Holder))])))),
        CompareControl { Objects: ObjectSelector { Filter: { } filter } all, ComparedTo: { } other } than => new Arithmetic(Controlled(all, filter, than.Player), "Difference", Controlled(all, filter, other)),
        _ => null,
    };

    static CountOf Controlled(ObjectSelector all, ObjectFilter filter, Selector player) =>
        new(all with { Binding = null, Filter = filter with { Controller = new Controlled(Named(player)) } });

    /// <summary>What the condition targets is meant again, and not targeted a second time.</summary>
    static T Named<T>(T node) where T : IrNode => (T)SelfReferenceRepair.Rewrite(node, x => x switch
    {
        PlayerSelector { Binding: { } binding } => new Reference(binding, "that player"),
        ObjectSelector { Binding: { } binding, Quantifier: Quantifier.Target } => new Reference(binding, "that"),
        _ => x,
    });
}
