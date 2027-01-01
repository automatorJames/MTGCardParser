using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever a Mountain you control enters, if you control at least five other Mountains" (Valakut, the Molten Pinnacle; Roiling Canopy): five besides the
/// one that entered. They had been counted as other than the source of the ability, which is no Mountain, so that the new one was one of the five.
/// </summary>
public static class OthersThanTheOneEntering
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => ability is TriggeredAbility { Trigger: ObjectEvent { Events: ["EntersTheBattlefield"], Subject: ObjectSelector { Quantifier: Quantifier.Any, Other: false, Binding: { } entered, Filter.Kinds: { Count: > 0 } kinds } }, If: not null } triggered
            ? triggered with { If = Besides(triggered.If, entered, kinds), Effect = Besides(triggered.Effect, entered, kinds) } : ability).ToList();

    static T Besides<T>(T said, string entered, IReadOnlyList<Term> kinds) where T : IrNode =>
        (T)SelfReferenceRepair.Rewrite(said, node =>
            node is Controls { Objects: ObjectSelector { Other: true, Filter: { Kinds: { } others } filter } counted } controls && others.SequenceEqual(kinds)
                ? controls with { Objects = counted with { Other = false, Filter = filter with { With = [.. filter.With ?? [], new Related(Relation.OtherThan, new Reference(entered, "it"))] } } }
                : node);
}
