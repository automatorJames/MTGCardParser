using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When this creature dies, you may pay {x}. If you do, return another target zombie creature card with mana value x from your graveyard to the
/// battlefield" (Relentless Dead): the target is chosen as the ability goes on the stack, before there is an x. Any such card may be chosen, and it
/// returns if what is then paid is its mana value. ("When you do" makes a trigger of its own, whose target is chosen once x is known.)
/// </summary>
public static class TargetWorthWhatIsPaid
{
    const string Chosen = "#worth-what-is-paid";

    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is TriggeredAbility { Effect: Sequence sequence } triggered && OnceKnown(sequence) is { } known ? triggered with { Effect = known } : node)).ToList();

    static Sequence OnceKnown(Sequence sequence)
    {
        if (sequence.Steps is not [Optional { Effect: PayCost { Cost: PayMana { Symbols: ["{x}"] } } } pays, Conditional
            {
                If: OutcomeCondition { Result: "Did" } did, Else: null,
                Then: ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: null, Filter: { With: { } with } filter } target } move,
            } then]
            || with.OfType<CharacteristicBound>().FirstOrDefault(x => x is { Characteristics: ["ManaValue"], Value: Variable { Name: "X" }, Comparison: Comparison.Equal }) is not { } bound)
            return null;
        IReadOnlyList<Predicate> others = with.Where(x => !ReferenceEquals(x, bound)).ToList();
        var any = target with { Binding = Chosen, Filter = filter with { With = others.Count > 0 ? others : null } };
        var worth = new CompareCount(new CharacteristicOf(new Reference(Chosen, "that card"), "ManaValue"), Comparison.Equal, bound.Value);
        return new Sequence([pays, then with { If = new And([did, worth]), Then = move with { Objects = any } }]);
    }
}
