using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Choose target creature an opponent controls. When that creature dies this turn, you gain 3 life. Target creature you control fights
/// that creature" (Time to Feed): the fight is a sentence of the spell's own and not of what happens when the creature dies, and "that
/// creature" is the one chosen, not the one that fights it.
/// </summary>
public static class AfterItIsSetUp
{
    static readonly Regex _fights = new(@"\bwhen that creature dies this turn, [^.]*\. target creature you control fights that creature\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_fights.IsMatch(text))
            return abilities;
        for (var i = 1; i < abilities.Count; i++)
            if (abilities[i - 1] is SpellAbility { Effect: ChooseEffect chosen } spell
                && abilities[i] is TriggeredAbility { Trigger: ObjectEvent { Only: "ThisTurn", Subject: Reference { Binding: { } dying } }, Effect: Sequence { Steps: [_, .., Fight { Opponent: Reference foe } fight] steps } } dies)
                return [.. abilities.Take(i - 1), spell with { Effect = new Sequence([chosen, fight with { Opponent = foe with { Binding = dying } }]) },
                    dies with { Effect = steps.Count == 2 ? steps[0] : new Sequence([.. steps.Take(steps.Count - 1)]) }, .. abilities.Skip(i + 1)];
        return abilities;
    }
}
