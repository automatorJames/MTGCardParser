using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "10—19 | Exile the top two cards of your library. You may play them this turn." (Chaos Channeler), "15+ | Scry X, then
/// draw X cards." (Diviner's Portent), "1-9 | Each player draws a card." (Mathise, Surge Channeler): a row of a die's table
/// says all of its sentences of the rolls it names. The grammar gives the row its first sentence only and leaves the others
/// abilities of their own, which happened whatever the roll, or on a permanent never; and it reads "15+" and "1-9" as the
/// charge counters of a spacecraft, which have the same look.
/// </summary>
public static partial class DieRows
{
    /// <summary>The highest result of a row without one ("15+"): beyond any die and what is added to it.</summary>
    const int NoLimit = 9999;

    [GeneratedRegex(@"^(?<low>\d+)(?:\s*[-–—]\s*(?<high>\d+)|(?<more>\+))?\s*\|")]
    private static partial Regex Row();

    /// <summary>The line's row with all it says, where it is one and its card is no spacecraft or planet (<paramref name="stationed"/>).</summary>
    public static List<Ability> Restore(List<Ability> abilities, IReadOnlyList<int> reminders, string text, bool stationed)
    {
        if (stationed || abilities.Count == 0 || Row().Match(text ?? "") is not { Success: true } range)
            return abilities;
        var low = int.Parse(range.Groups["low"].Value);
        var high = range.Groups["more"].Success ? NoLimit : range.Groups["high"].Success ? int.Parse(range.Groups["high"].Value) : low;
        var first = abilities[0] switch
        {
            DieResultRow row => row.Effect,
            StationThresholdRow { Ability: var said } => EffectOf(said),
            _ => null,
        };
        if (first is null)
            return abilities;
        List<Effect> steps = [.. StepsOf(first)];
        List<Ability> kept = [];
        for (var i = 1; i < abilities.Count; i++)
            // What of the row isn't an effect (a trigger of its own, opaque text) stays where it was, and what follows it.
            if (kept.Count == 0 && !reminders.Contains(i) && EffectOf(abilities[i]) is { } next)
                steps.AddRange(StepsOf(next));
            else
                kept.Add(abilities[i]);
        // Reminder text is told apart by its place on the line: a row that has some keeps its places unless only it is left.
        if (reminders.Count > 0 && kept.Count != abilities.Count - 1)
            return abilities;
        return [new DieResultRow(low, high, steps is [var only] ? only : new Sequence(ItAfterThatCreature(steps))), .. kept];
    }

    /// <summary>"Tap that creature. It doesn't untap during its controller's next untap step" (Scion of Stygia): that creature, chosen on the line
    /// above, and not the one that has the ability.</summary>
    static List<Effect> ItAfterThatCreature(List<Effect> steps)
    {
        var named = steps.FindIndex(x => NodeWalker.Nodes(x).Any(n => n is Reference { Binding: null, Text: "that creature" }));
        return named < 0 ? steps : steps.Select((step, i) => i <= named || step is not DoesntUntap ? step
            : (Effect)SelfReferenceRepair.Rewrite(step, node => node is Reference { Binding: null, Text: "it" or "its" } it ? it with { Text = "that creature" } : node)).ToList();
    }

    static Effect EffectOf(Ability ability) => ability switch
    {
        SpellAbility spell => spell.Effect,
        EffectLine line => line.Effect,
        StaticAbility { While: null, Effect: DoesntUntap untapped } => untapped,
        // "Put a creature card … onto the battlefield under your control. When that creature dies, its owner loses the game" (The Deck of
        // Many Things): a trigger the roll sets up, about what the row put there.
        TriggeredAbility { If: null, Trigger: ObjectEvent { Subject: Reference { Text: "that creature" } } when } later => new Delayed(when, later.Effect),
        _ => null,
    };

    static IEnumerable<Effect> StepsOf(Effect effect) => effect is Sequence sequence ? sequence.Steps : [effect];
}
