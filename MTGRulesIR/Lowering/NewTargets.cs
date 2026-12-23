using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Change the target of target spell that targets only a player. The new target must be a player" (Rebound): what the second sentence says
/// belongs to the change the first one makes.
/// </summary>
public static class NewTargets
{
    public const string Mark = "the new target";

    public static List<Ability> Restore(List<Ability> abilities)
    {
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Sequence { Steps: [ChangeTargets { To: null } first, ChangeTargets { Spell: Reference { Text: Mark }, To: { } it }] } ? first with { To = it }
            : node is Sequence sequence ? AimedAt(sequence) : node)).ToList();
        for (var i = 0; i + 1 < abilities.Count; i++)
        {
            if (EffectOf(abilities[i + 1]) is not ChangeTargets { Spell: Reference { Text: Mark }, To: { } to })
                continue;
            var changed = 0;
            var joined = (Ability)SelfReferenceRepair.Rewrite(abilities[i], node =>
            {
                if (node is not ChangeTargets { To: null } change || change.Spell is Reference { Text: Mark })
                    return node;
                changed++;
                return change with { To = to };
            });
            if (changed != 1)
                continue;
            abilities = [.. abilities[..i], joined, .. abilities[(i + 2)..]];
        }
        return abilities;
    }

    /// <summary>
    /// "You may copy that spell. The copy targets Ivy": if it's copied. "Create a token, then copy that spell. The copy targets that token":
    /// the copy is made for that token.
    /// </summary>
    static Sequence AimedAt(Sequence sequence)
    {
        var steps = sequence.Steps.ToList();
        for (var i = 1; i < steps.Count; i++)
        {
            if (steps[i] is not ChangeTargets { Spell: ObjectSelector { Filter.Kinds: [{ Value: "TheCopy" }] }, To: { } to } change)
                continue;
            if (steps[i - 1] is Optional { Effect: CopySpell, Chooser: { } chooser })
                steps[i] = new Conditional(new OutcomeCondition(chooser, "Did"), change);
            else if (steps[i - 1] is CopySpell { ForEachTarget: null } copy && to is ObjectSelector { Quantifier: Quantifier.Those })
            {
                // (The spell that set it off, not the token made since.)
                steps[i - 1] = copy with { ForEachTarget = to, Spell = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("ThatSpell", nameof(ObjectKind))])) };
                steps.RemoveAt(i--);
            }
        }
        return steps.Zip(sequence.Steps).All(x => ReferenceEquals(x.First, x.Second)) && steps.Count == sequence.Steps.Count ? sequence : sequence with { Steps = steps };
    }

    static Effect EffectOf(Ability ability) => ability switch
    {
        SpellAbility spell => spell.Effect,
        EffectLine line => line.Effect,
        _ => null,
    };
}
