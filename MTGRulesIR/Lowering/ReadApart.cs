using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>What is made right of a line that was read in parts, each sentence or half by itself.</summary>
public static class ReadApart
{
    /// <summary>
    /// "You gain x life if {g} was spent to cast this spell and x life if {w} was spent to cast this spell" (Dawnglow Infusion): where both
    /// hold it's x + x life gained at once, for which an ability triggers once. Read as two sentences it was two gains.
    /// </summary>
    public static List<Ability> GainedAtOnce(List<Ability> abilities)
    {
        for (var i = 0; i + 1 < abilities.Count; i++)
            if (abilities[i] is SpellAbility { Effect: Conditional { If: ManaSpent one, Then: GainLife gained, Else: null } } first && abilities[i + 1] is SpellAbility { Effect: Conditional { If: ManaSpent, Then: GainLife more, Else: null } other }
                && IrJson.Serialize(gained) == IrJson.Serialize(more))
                return [.. abilities.Take(i), first with { Effect = new Conditional(one, other with { Then = gained with { Amount = new Scaled(gained.Amount, "Twice") }, Else = gained }, other) }, .. abilities.Skip(i + 2)];
        return abilities;
    }

    /// <summary>"Exile any number of target creatures and all auras attached to them" (Silence the Believers): to the creatures, where the half about the auras had nothing else to mean than the auras.</summary>
    public static List<Ability> AttachedToTheOthers(List<Ability> abilities) =>
        [.. abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Union { Conjunction: Connective.And, Members: [ObjectSelector { Quantifier: Quantifier.Target, Binding: { } hosts } wearers, ObjectSelector { Filter.With: { } narrowed } worn] } both && narrowed.Any(Loose)
                ? both with { Members = [wearers, worn with { Filter = worn.Filter with { With = [.. narrowed.Select(x => Loose(x) ? new Related(Relation.AttachedTo, new Reference(hosts, "them")) : x)] } }] } : node))];

    static bool Loose(Predicate predicate) => predicate is Related { Relation: Relation.AttachedTo, To: Reference { Binding: null, Text: "them" } };
}
