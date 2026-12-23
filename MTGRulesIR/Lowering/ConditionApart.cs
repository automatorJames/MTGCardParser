using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever you attack, if a pirate and a vehicle attacked this combat, draw three cards", where the condition is read when it is said
/// last and not after the trigger, or the other way around: what happens is read without the condition, the condition with the least that
/// can happen ("… draw a card if a pirate and a vehicle attacked this combat"), and it stands where the card says it. One that stands
/// straight after the trigger is asked as the ability triggers and as it resolves (603.4); one said last only as it resolves.
/// </summary>
public static class ConditionApart
{
    const string When = @"^(?<when>(?:[^.""—]{1,40} — )?(?:when|whenever|at) [^.""]*?), ";
    static readonly Regex _after = new(When + @"(?<if>if [^.""]*?), (?<then>.+)$", RegexOptions.IgnoreCase);
    static readonly Regex _last = new(When + @"(?<then>[^.""]*?) (?<if>if [^.,""]*)\.$", RegexOptions.IgnoreCase);
    // What happens speaks of something only the condition names: "if two or more players …, those players".
    static readonly Regex _names = new(@"\b(?:an?|another|one or more|two or more|any|each|one|two|three)\b", RegexOptions.IgnoreCase);
    static readonly Regex _backTo = new(@"\b(?:those|that|they|them|their|it|its|other|instead|this way)\b", RegexOptions.IgnoreCase);

    /// <param name="read">A line's abilities, if all of it is read.</param>
    public static List<Ability> Read(string text, Func<string, List<Ability>> read)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        foreach (Match match in _after.Matches(said).Concat(_last.Matches(said)))
        {
            var (when, asks, then, last) = (match.Groups["when"].Value, match.Groups["if"].Value, match.Groups["then"].Value, match.Groups["then"].Index < match.Groups["if"].Index);
            if (!last && _names.IsMatch(asks) && _backTo.IsMatch(then) || read($"{when}, {then}{(last ? "." : "")}") is not [.. var others, var final] || Bare(final) is not { If: null } happens)
                continue;
            foreach (var least in new[] { $"{when}, draw a card {asks}.", $"{when}, {asks}, draw a card." })
                if (read(least) is [var asked] && Bare(asked) is { } triggers && Asked(triggers) is { } condition && Halves.Same(triggers.Trigger, happens.Trigger))
                    return [.. others, In(final, last ? happens with { Effect = new Conditional(Named(condition, happens), happens.Effect, Closing: true) } : happens with { If = Named(condition, happens) })];
        }
        return null;
    }

    static TriggeredAbility Bare(Ability ability) => ability switch { TriggeredAbility triggered => triggered, FlavorAbility { Ability: TriggeredAbility named } => named, _ => null };

    static Ability In(Ability ability, TriggeredAbility triggered) => ability is FlavorAbility named ? named with { Ability = triggered } : triggered;

    static Condition Asked(TriggeredAbility ability) => ability.Effect switch
    {
        Conditional { Then: Draw, Else: null, If: { } closing } => closing,
        Draw => ability.If,
        _ => null,
    };

    /// <summary>The condition's own names for things, kept apart from those of what happens; the trigger's are both's.</summary>
    static Condition Named(Condition condition, TriggeredAbility happens)
    {
        var shared = NodeWalker.Nodes(happens.Trigger).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        string Own(string binding) => binding is null || shared.Contains(binding) ? binding : binding + "if";
        return (Condition)SelfReferenceRepair.Rewrite(condition, node => node switch
        {
            Reference { Binding: not null } reference => reference with { Binding = Own(reference.Binding) },
            ObjectSelector { Binding: not null } selector => selector with { Binding = Own(selector.Binding) },
            PlayerSelector { Binding: not null } player => player with { Binding = Own(player.Binding) },
            _ => node,
        });
    }
}
