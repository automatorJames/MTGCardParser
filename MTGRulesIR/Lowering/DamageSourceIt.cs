using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "This spell deals 2 damage to target creature. If you control three or more snow permanents, it deals 3 damage instead."
/// (Frost Bite, Shivan Fire, Torch the Tower; Stalking Yeti's and Acolyte of the Inferno's "it deals damage … to that
/// creature"): the "it" that deals the damage lowers bound to the creature it's dealt to, so the target dealt damage to
/// itself. Where a damage source is a plain "it" bound to what the line deals damage to, and the line doesn't say "itself"
/// (Cut Propulsion), the source is the card. "That creature deals damage" (a fight) is left as it is.
/// </summary>
public static class DamageSourceIt
{
    static readonly System.Text.RegularExpressions.Regex _spellDeals = new(@"\bif this spell was [^.,]*, it deals\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || text.Contains("itself", StringComparison.OrdinalIgnoreCase))
            return abilities;
        // "Destroy target artifact or enchantment. If this spell was kicked, it deals damage …" (Orim's Thunder, Jilt): the spell deals
        // it, and not the permanent destroyed.
        if (_spellDeals.IsMatch(text))
            abilities = abilities.Select(ability => ability is not SpellAbility ? ability : (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is Conditional { If: WasCastWith { Spell: Self }, Then: { } then } kicked
                    ? kicked with { Then = (Effect)SelfReferenceRepair.Rewrite(then, x => x is DealDamage { Source: Reference { Text: "it" } } dealt ? dealt with { Source = new Self() } : x) } : node)).ToList();
        var damaged = abilities.SelectMany(a => NodeWalker.Nodes(a)).OfType<DealDamage>()
            .SelectMany(d => d.Portions ?? []).Select(p => p.To switch { ObjectSelector { Binding: { } b } => b, Reference { Binding: { } r } => r, _ => null })
            .Where(x => x is not null).ToHashSet();
        if (damaged.Count == 0)
            return abilities;
        // (Not in a replacement or a static: "if a source would deal damage …, it deals that much minus 1 instead" means that source.)
        return abilities.Select(ability => ability is ReplacementAbility or StaticAbility ? ability : (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is DealDamage { Source: Reference { Text: "it", Binding: { } bound } } damage && damaged.Contains(bound) ? damage with { Source = new Self() } : node)).ToList();
    }
}
