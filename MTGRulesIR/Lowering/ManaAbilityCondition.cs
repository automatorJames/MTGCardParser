using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever you activate an ability, if it isn't a mana ability, you may pay {2}. If you do, copy that ability.": the
/// condition is about the ability the trigger names, and says the same as "an ability that isn't a mana ability" does.
/// It is taken from the first step of the effect and given to the trigger's abilities as that qualifier.
/// </summary>
public static class ManaAbilityCondition
{
    public const string Glyph = "IsManaAbility";

    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => ability switch
        {
            TriggeredAbility { Trigger: PlayerAction { Action: "Activate", What: ObjectSelector { Filter: var filter } what } action, Effect: var effect } triggered
                when Unconditioned(effect) is { } rest =>
                triggered with
                {
                    Trigger = action with
                    {
                        What = what with
                        {
                            Filter = (filter ?? new ObjectFilter()) with { Qualifiers = [.. filter?.Qualifiers ?? [], new Qualifier("Mana", true, "AbilityKindWord")] },
                        },
                    },
                    Effect = rest,
                },
            _ => ability,
        }).ToList();

    /// <summary>The effect without its leading "if it isn't a mana ability", or null when it has none.</summary>
    static Effect Unconditioned(Effect effect) =>
        effect switch
        {
            Conditional { If: OpaqueCondition { Glyph: Glyph, Text: var text }, Then: var then, Else: null } when text.Contains("isn't") => then,
            Sequence { Steps: { Count: > 0 } steps } when Unconditioned(steps[0]) is { } bare => new Sequence([bare, .. steps.Skip(1)]),
            _ => null,
        };
}
