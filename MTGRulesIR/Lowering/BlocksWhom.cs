using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Put a +1/+1 counter on target creature you control. Another target creature blocks it this turn if able" (Feral Contest),
/// "whenever equipped creature attacks, you may have target creature block it" (Grappling Hook): the "it" that is blocked
/// lowers as the card itself. In a spell it is the creature targeted before, in a trigger about another creature that one.
/// </summary>
public static class BlocksWhom
{
    static readonly System.Text.RegularExpressions.Regex _blocksIt = new(@"\bblocks? it\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_blocksIt.IsMatch(text))
            return abilities;
        string earlier = null;
        return abilities.Select(ability =>
        {
            switch (ability)
            {
                case TriggeredAbility { Trigger: ObjectEvent { Subject: not (null or Self) } } trigger:
                    return trigger with { Effect = Blocked(trigger.Effect, new Reference(null, "it")) };
                case SpellAbility spell:
                    var mended = earlier is null ? spell : spell with { Effect = Blocked(spell.Effect, new Reference(earlier, "it")) };
                    earlier ??= NodeWalker.Nodes(spell.Effect).OfType<ObjectSelector>().FirstOrDefault(x => x is { Quantifier: Quantifier.Target, Binding: not null })?.Binding;
                    return mended;
                default:
                    return ability;
            }
        }).ToList();
    }

    static Effect Blocked(Effect effect, Reference it) =>
        (Effect)SelfReferenceRepair.Rewrite(effect, node => node is MustBlock { Attacker: Self } must ? must with { Attacker = it } : node);
}
