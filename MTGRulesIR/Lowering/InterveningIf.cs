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
        return abilities.Select(Lift).Select(AsItDied).ToList();
    }

    /// <summary>"When this creature dies, if it's not a spirit, …": of what it was as it died, and not of the card in the graveyard.</summary>
    static Ability AsItDied(Ability ability)
    {
        if (ability is not TriggeredAbility { Trigger: ObjectEvent { Subject: Self, Events: ["Dies"] }, If: IsKind { Object: Self, Qualified: null, Kinds: [{ Vocabulary: "CreatureType" }] } kind } triggered)
            return ability;
        var was = new ObjectIs(kind.Object, kind.Kinds, kind.Negated, "Was");
        return triggered with { If = was, Effect = triggered.Effect switch
        {
            Conditional only when kind.Equals(only.If) => only with { If = was },
            Sequence { Steps: [Conditional first, ..] } steps when kind.Equals(first.If) => steps with { Steps = [first with { If = was }, .. steps.Steps.Skip(1)] },
            var other => other,
        } };
    }

    static Ability Lift(Ability ability) => ability switch
    {
        LabeledAbility labeled => labeled with { Ability = Lift(labeled.Ability) },
        // Under a flavor word as under an ability word ("cold breath — when …, if …").
        FlavorAbility flavor => flavor with { Ability = Lift(flavor.Ability) },
        TriggeredAbility { If: null, Effect: Conditional { Else: null } only } triggered => triggered with { If = only.If },
        // "…, if it entered from your graveyard, exile it. If you do, …": what was done under the condition is what the "if you do" asks about.
        TriggeredAbility { If: null, Effect: Sequence { Steps: [Conditional { Else: null, Then: Sacrifice or Exile or ChangeZone } first, Conditional { If: OutcomeCondition { Result: "Did" } }, ..] } done } triggered =>
            triggered with { If = first.If, Effect = first with { Then = new Sequence([first.Then, .. done.Steps.Skip(1)]) } },
        TriggeredAbility { If: null, Effect: Sequence { Steps: [Conditional { Else: null } first, ..] } } triggered => triggered with { If = first.If },
        _ => ability,
    };
}
