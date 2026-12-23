using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "At the beginning of your upkeep, discard a card if you don't control an Ogre" (Gutwrencher Oni), "when this creature enters, sacrifice
/// it unless {U} was spent to cast it": no intervening "if", which stands straight after the trigger (603.4). The ability triggers
/// whatever is so then, and asks only as it resolves. In the record both are an effect under a condition, so a closing one is marked.
/// </summary>
public static class ClosingIf
{
    static readonly Regex _aside = new(@"\([^()]*\)");

    /// <summary>A trigger with an "if" straight after a comma somewhere behind it: left as it is, whichever the "if" is.</summary>
    static readonly Regex _intervening = new(@"\b(?:when|whenever|at)\b[^.]*,\s*if\b", RegexOptions.IgnoreCase);

    static readonly Regex _closes = new(@"[^,.\s]\s+(?:if|unless)\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || _aside.Replace(text, "") is var said && (_intervening.IsMatch(said) || !_closes.IsMatch(said)))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            TriggeredAbility { If: null, Effect: Conditional { Closing: null, Else: null } only } triggered => triggered with { Effect = only with { Closing = true } },
            TriggeredAbility { If: null, Effect: Sequence { Steps: [Conditional { Closing: null, Else: null } first, ..] } steps } triggered =>
                triggered with { Effect = steps with { Steps = [first with { Closing = true }, .. steps.Steps.Skip(1)] } },
            // "At the beginning of the next end step, destroy that creature if it attacked this turn" (Berserk).
            Delayed { Effect: Conditional { Closing: null, Else: null } later } delayed => delayed with { Effect = later with { Closing = true } },
            _ => node,
        })).ToList();
    }
}
