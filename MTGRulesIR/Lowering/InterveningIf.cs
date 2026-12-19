using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever this creature enters or attacks, if there are four or more card types among cards in your graveyard, …"
/// (Omnivorous Flytrap): an intervening "if" (603.4), checked as the event happens and again on resolution, but lowered
/// as a conditional inside the effect, so the ability triggered (and asked for targets) whatever the condition. Where the
/// line's trigger is followed straight by ", if", the effect's leading conditional (with no otherwise) is also the trigger's
/// condition. It stays in the effect too: checked again as the ability resolves (as 603.4 has it), it binds what the effect
/// goes on to name ("that much damage", "that player", "it").
/// </summary>
public static class InterveningIf
{
    static readonly Regex _intervening = new(@"^(?:[^—]*—\s*)?(?:when|whenever|at)\b[^,""]*,\s*if\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_intervening.IsMatch(text.Trim()))
            return abilities;
        return abilities.Select(Lift).ToList();
    }

    static Ability Lift(Ability ability) => ability switch
    {
        LabeledAbility labeled => labeled with { Ability = Lift(labeled.Ability) },
        // Under a flavor word as under an ability word ("cold breath — when …, if …").
        FlavorAbility flavor => flavor with { Ability = Lift(flavor.Ability) },
        TriggeredAbility { If: null, Effect: Conditional { Else: null } only } triggered => triggered with { If = only.If },
        TriggeredAbility { If: null, Effect: Sequence { Steps: [Conditional { Else: null } first, ..] } } triggered => triggered with { If = first.If },
        _ => ability,
    };
}
