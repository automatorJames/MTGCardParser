using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever this creature enters or attacks, if there are four or more card types among cards in your graveyard, …"
/// (Omnivorous Flytrap): an intervening "if" (603.4), checked as the event happens and again on resolution, but lowered
/// as a conditional inside the effect, so the ability triggered (and asked for targets) whatever the condition. Where the
/// line's trigger is followed straight by ", if", the effect's leading conditional (with no otherwise) is also the trigger's
/// condition. It stays in the effect too: checked again as the ability resolves (as 603.4 has it), it binds what the effect
/// goes on to name ("that much damage", "that player", "it"). And where the condition is only the trigger's (a meaning
/// written by hand says it once), what happens is made conditional on it too, where it may stop being true meanwhile.
/// </summary>
public static class InterveningIf
{
    static readonly Regex _intervening = new(@"^(?:[^—]*—\s*)?(?:when|whenever|at)\b[^,""]*,\s*if\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_intervening.IsMatch(text.Trim()))
            return abilities;
        return abilities.Select(Lift).Select(Recheck).Select(OfTheWhole).Select(AsItDied).ToList();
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

    /// <summary>"When this aura enters, if enchanted permanent is a creature with the greatest power, draw a card": no card, with a greater one there as it resolves.</summary>
    static Ability Recheck(Ability ability) => ability switch
    {
        LabeledAbility labeled => labeled with { Ability = Recheck(labeled.Ability) },
        FlavorAbility flavor => flavor with { Ability = Recheck(flavor.Ability) },
        TriggeredAbility { If: { } condition, Effect: { } effect } triggered when MayChange(condition) && !LedBy(condition, effect) => triggered with { Effect = new Conditional(condition, effect) },
        _ => ability,
    };

    /// <summary>
    /// "At the beginning of your second main phase, if this creature is tapped, draw a card if you control a glimmer creature. If you don't
    /// control one, create …" (Glimmer Seeker): the condition is asked again of all the ability does, and not of its first sentence alone.
    /// </summary>
    static Ability OfTheWhole(Ability ability) => ability switch
    {
        LabeledAbility labeled => labeled with { Ability = OfTheWhole(labeled.Ability) },
        FlavorAbility flavor => flavor with { Ability = OfTheWhole(flavor.Ability) },
        TriggeredAbility { If: { } condition, Effect: Sequence { Steps: [Conditional { Else: null } first, _, ..] steps } } triggered when (MayChange(condition) || condition is ObjectIs { Tense: "Is" }) && Halves.Same(condition, first.If)
            => triggered with { Effect = new Conditional(condition, new Sequence([first.Then, .. steps.Skip(1)])) },
        _ => ability,
    };

    static bool LedBy(Condition condition, Effect effect) => effect switch
    {
        Conditional done => Halves.Same(condition, done.If),
        Sequence { Steps: [var first, ..] } => LedBy(condition, first),
        _ => false,
    };

    /// <summary>A condition about how things are, and not about what the event was or what has happened.</summary>
    static bool MayChange(Condition condition) => condition switch
    {
        And { Conditions: var all } => all.Any(MayChange),
        Or { Conditions: var any } => any.All(MayChange),
        Not { Condition: var one } => MayChange(one),
        // "If it had counters on it", "if it was historic", "if life was paid to activate it", "if it was crewed by exactly two creatures": as it was.
        HasCountersCondition { Tense: "Had" } or IsKind { Object: Reference { Text: "it was" } } or CompareCount { Count: Special } => false,
        CompareCount counted when NodeWalker.Nodes(counted).Any(x => x is ObjectEvent { Events: [var done, ..] } && done == "CrewsAVehicle") => false,
        Controls or CompareCount or CompareControl or CountCondition or HandSize or ThereAre or HasDesignation or HasCountersCondition or IsKind or HasKeywordsCondition => true,
        _ => false,
    };
}
