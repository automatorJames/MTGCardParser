using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "That player loses 1 life at the beginning of their next draw step unless they pay {1} before that draw step" (Nafs Asp): paid at any time
/// until then, and no longer once the step has begun. The words it is read in (SaidOtherwise) say only that the loss can be paid off.
/// </summary>
public static class PaidBeforehand
{
    static readonly Regex _before = new(@"\bunless\b[^.]*\bpays?\b[^.]*\bbefore that (?:\w+ )?step\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        string.IsNullOrEmpty(text) || !_before.IsMatch(text) ? abilities
            : [.. abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is Delayed { When: PhaseEvent, Effect: UnlessPaid unless } later ? later with { Effect = unless with { Beforehand = true } } : node))];
}
