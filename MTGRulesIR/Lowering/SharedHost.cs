using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Equipped creature has ward {2}, is an assassin in addition to its other types, and can't be blocked" (Brotherhood Regalia),
/// "enchanted creature gets +3/+3, must be blocked if able, and is goaded" (Predatory Impetus): every item of the list is said of
/// the creature it begins with. Items with no subject of their own had been given to the Equipment or Aura itself.
/// </summary>
public static class SharedHost
{
    static readonly Regex _host = new(@"^(equipped|enchanted|fortified) \w+ ", RegexOptions.IgnoreCase);
    static readonly Regex _quoted = new("\"[^\"]*\"");
    static readonly Regex _aside = new(@"\([^()]*\)");
    static readonly Regex _itself = new(@"\{this\}|\bthis (aura|equipment|artifact|enchantment|permanent|card)\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_host.IsMatch(text) || _itself.IsMatch(_quoted.Replace(_aside.Replace(text, ""), "")))
            return abilities;
        return abilities.Select(ability => ability switch
        {
            StaticAbility { Effect: Sequence said } line => line with { Effect = Shared(said) },
            EffectLine { Effect: Sequence said } line => line with { Effect = Shared(said) },
            _ => ability,
        }).ToList();
    }

    static Effect Shared(Sequence said)
    {
        if (HostOf(said.Steps[0]) is not { } host)
            return said;
        List<Effect> steps = [];
        foreach (var step in said.Steps)
            switch (step)
            {
                // "And has flying, vigilance, and lifelink" (On Serra's Wings): words of the one list of keywords.
                case KeywordAction { Objects: null, Other: null or { Count: 0 }, Actions: { } more } when steps.LastOrDefault() is Pump { Keywords: { Count: > 0 } before, Duration: null } given && more.All(x => x is { Amount: null, Cost: null }):
                    steps[^1] = given with { Keywords = [.. before, .. more] };
                    break;
                default:
                    steps.Add(step switch
                    {
                        BecomesAspect { Objects: null or Self } x => x with { Objects = host },
                        Animate { Objects: null or Self } x => x with { Objects = host },
                        GrantAbility { Objects: null or Self } x => x with { Objects = host },
                        CombatRestriction { Objects: null or Self } x => x with { Objects = host },
                        MustBeBlocked { Objects: null or Self } x => x with { Objects = host },
                        MustCombat { Objects: null or Self } x => x with { Objects = host },
                        Pump { Objects: null or Self } x => x with { Objects = host },
                        _ => step,
                    });
                    break;
            }
        return steps.SequenceEqual(said.Steps, ReferenceEqualityComparer.Instance) ? said : new Sequence(steps);
    }

    static Selector HostOf(Effect step) =>
        step switch { Pump x => x.Objects, BecomesAspect x => x.Objects, GrantAbility x => x.Objects, CombatRestriction x => x.Objects, Animate x => x.Objects, _ => null } is ObjectSelector { Quantifier: Quantifier.Attached } host ? host : null;
}
