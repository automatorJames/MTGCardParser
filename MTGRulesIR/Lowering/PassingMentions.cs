using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Choose target creature you don't control and tap it. If you control a creature with a counter on it, the chosen creature doesn't
/// untap …" (Celestial Regulator), "deals 2 damage to target creature. If you control a black permanent, destroy the creature instead"
/// (Dark Temper): what the effect goes on with is the target, and not the thing a condition asks for in passing. And "each of those
/// creatures deals damage equal to its power to Polukranos", "each other Bird you control deals damage equal to its power" (Bartz and Boko):
/// each its own power, and not that of the one the line is about.
/// </summary>
public static class PassingMentions
{
    static readonly Regex _named = new(@"^(?:the chosen|the|that|those) (?<noun>creature|permanent|artifact|enchantment|land|planeswalker)s?$", RegexOptions.IgnoreCase);
    static readonly Regex _eachItsOwn = new(@"\beach (?:of those (?:creatures|permanents)|other \w+ you control) deals damage equal to its (?:power|toughness)\b", RegexOptions.IgnoreCase);
    static readonly Regex _counterOr = new(@"\bput (?:a|an) [^.,]*? counter or (?:a|an) [^.,]*? counter on\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var targets = abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).ToList();
        if (targets.Count == 1)
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Conditional asked ? ToTheTarget(asked, targets[0]) : node)).ToList();
        if (_eachItsOwn.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is DealDamage { Source: ObjectSelector { Quantifier: Quantifier.Those or Quantifier.Each } those } damage
                ? ItsOwn(damage, those, abilities) : node)).ToList();
        if (_counterOr.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: [PutCounters one, PutCounters other] }
                && one.Counters.Kind is not null && other.Counters.Kind is not null && one.Counters.Kind != other.Counters.Kind ? new ChoiceOf([one, other]) : node)).ToList();
        return abilities;
    }

    static Conditional ToTheTarget(Conditional asked, ObjectSelector target)
    {
        var mentioned = NodeWalker.Nodes(asked.If).OfType<Controls>().SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Any, Binding: not null }).Select(x => x.Binding).ToHashSet();
        if (mentioned.Count == 0 || mentioned.Contains(target.Binding) || NodeWalker.Nodes(asked).Any(x => ReferenceEquals(x, target)))
            return asked;
        return asked with
        {
            Then = (Effect)SelfReferenceRepair.Rewrite(asked.Then, node => node is Reference { Binding: { } binding, Text: { } said } reference && mentioned.Contains(binding)
                && _named.Match(said) is { Success: true } match && target.Filter?.Kinds?.Any(x => x.Value.Equals(match.Groups["noun"].Value, StringComparison.OrdinalIgnoreCase)) == true
                ? reference with { Binding = target.Binding } : node),
        };
    }

    static DealDamage ItsOwn(DealDamage damage, ObjectSelector those, List<Ability> abilities)
    {
        if (!damage.Portions.Any(x => x.Amount is CharacteristicOf { Of: Self }))
            return damage;
        var used = abilities.SelectMany(NodeWalker.Nodes).Select(x => x switch { ObjectSelector o => o.Binding, PlayerSelector p => p.Binding, _ => null }).ToHashSet();
        var name = those.Binding ?? Enumerable.Range(1, 99).Select(x => $"#{x}").First(x => !used.Contains(x));
        return damage with
        {
            Source = those with { Binding = name },
            Portions = damage.Portions.Select(x => x.Amount is CharacteristicOf { Of: Self } own ? x with { Amount = own with { Of = new Reference(name, "its", "creature") } } : x).ToList(),
        };
    }
}
