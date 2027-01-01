using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When this creature blocks a creature, destroy both creatures" (Alaborn Zealot), "whenever equipped creature blocks or becomes blocked by a
/// creature, destroy both creatures" (Dead-Iron Sledge): the one the trigger is about and the one it met. "Both creatures" lowers as "those
/// creatures", which is only the one it met.
/// </summary>
public static class BothOfThem
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (text?.Contains("both creatures", StringComparison.OrdinalIgnoreCase) != true)
            return abilities;
        return abilities.Select(ability =>
        {
            if (ability is not TriggeredAbility { Trigger: CombatEncounterEvent { Other: ObjectSelector { Binding: { } other } } met } trigger)
                return ability;
            Selector one = met.Subject switch
            {
                null or Self => new Self(),
                ObjectSelector { Binding: { } subject } => new Reference(subject, "it"),
                _ => null,
            };
            return one is null ? ability : trigger with
            {
                Effect = (Effect)SelfReferenceRepair.Rewrite(trigger.Effect, node => node is ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: [{ Value: "Creature" }], Qualifiers: null, With: null } }
                    ? new Union([one, new Reference(other, "that creature")], Connective.And) : node),
            };
        }).ToList();
    }
}
