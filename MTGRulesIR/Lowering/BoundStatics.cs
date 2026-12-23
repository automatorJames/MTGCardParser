using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Tap target creature an opponent controls. It doesn't untap during its controller's untap step for as long as you control
/// this Saga." (Time of Ice, White Dragon, Wavecrash Triton, Xathrid Gorgon, Origin of Spider-Man): a sentence about what
/// the ability before it just targeted lowers as a static ability of its own, which names a target no static ability has and
/// so does nothing. Where a static ability (with no condition of its own) refers to a binding the ability before it on the
/// line made, it is that ability's next step.
/// </summary>
public static class BoundStatics
{
    /// <summary>Joins such statics to the ability before them, keeping <paramref name="reminders"/> in step with <paramref name="abilities"/>.</summary>
    public static void Restore(List<Ability> abilities, List<bool> reminders)
    {
        for (var i = abilities.Count - 1; i > 0; i--)
        {
            if (reminders[i] || reminders[i - 1])
                continue;
            if (Continues(abilities[i - 1], abilities[i]) is { } continued)
            {
                abilities[i - 1] = continued;
                abilities.RemoveAt(i);
                reminders.RemoveAt(i);
                continue;
            }
            if (abilities[i] is not StaticAbility { Effect: { } then, While: null })
                continue;
            // "Tap it and up to one target creature an opponent controls. They don't untap during their controllers' next untap steps"
            // (Dragon Turtle), "tap all nonland permanents target opponent controls. They don't untap …" (Kiora Bests the Sea God): what
            // was tapped, not this card alone nor the player.
            if (then is DoesntUntap { Step: { Phase: "UntapStep", Next: true, Whose: PlayerSelector { Of: Reference { Text: "their" } } } } they && Tapped(abilities[i - 1]) is { } tapped
                && (they.Objects is Self || they.Objects is Reference { Text: "they", Binding: { } who } && NodeWalker.Nodes(abilities[i - 1]).Any(x => x is PlayerSelector { Binding: { } player } && player == who))
                && Join(abilities[i - 1], they with { Objects = tapped }) is { } both)
            {
                abilities[i - 1] = both;
                abilities.RemoveAt(i);
                reminders.RemoveAt(i);
                continue;
            }
            var bound = NodeWalker.Nodes(abilities[i - 1]).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();
            // Or, unbound, "those creatures" after an ability with targets ("tap up to two target creatures you don't control.
            // Those creatures don't untap …", Saiba Trespassers' channel).
            var targets = NodeWalker.Nodes(abilities[i - 1]).OfType<ObjectSelector>().Any(x => x.Quantifier == Quantifier.Target);
            if (bound.Count == 0 || !NodeWalker.Nodes(then).OfType<Reference>().Any(x => x.Binding is { } binding ? bound.Contains(binding) : targets && x.Text is "that creature" or "those creatures" or "that permanent" or "those permanents"))
                continue;
            if (Join(abilities[i - 1], then) is not { } joined)
                continue;
            abilities[i - 1] = joined;
            abilities.RemoveAt(i);
            reminders.RemoveAt(i);
        }
    }

    /// <summary>
    /// A sentence that can only be the last ability going on: what holds this turn ("creature spells you cast this turn can't be countered", Domri, Anarch of Bolas; "the next
    /// spell you cast this turn costs {1} less", Mutated Cultist), and what is said of its target for a while ("its activated abilities can't
    /// be activated for as long as it remains tapped", Braided Net). Null for a sentence that stands by itself.
    /// </summary>
    static Ability Continues(Ability before, Ability after)
    {
        if (Inner(before) is not (TriggeredAbility or ActivatedAbility or ChapterAbility or LoyaltyAbility or Mode))
            return null;
        switch (after)
        {
            case StaticAbility { Effect: CantBeTargeted { Duration: null, Objects: ObjectSelector { Filter.With: { } narrowed } } barred, While: null } when narrowed.Any(x => x is CastBy { ThisTurn: true }):
                return Join(before, barred with { Duration = new ThisTurn() });
            case StaticAbility { Effect: CostModification { Spells: ObjectSelector { Filter.Qualifiers: { } qualifiers } } next, While: null } when qualifiers.Any(x => x.Quality == "Next") && qualifiers.Any(x => x.Quality == "ThisTurn"):
                return Join(before, next);
            case StaticAbility { Effect: { } lasting, While: Did { Effect: Remains { State: "Tapped" or "OnTheBattlefield" } } holds } when AboutTarget(before, lasting):
                return Join(before, new Lasting(lasting, new While(holds)));
            case EffectLine { Effect: Lasting { Effect: CantBeActivated } lasting } when AboutTarget(before, lasting):
                return Join(before, lasting);
            // "Target opponent gains control of target Horse you control. If they do, …" (Bill Ferny, Bree Swindler), said in one mode.
            case EffectLine { Effect: Conditional { If: OutcomeCondition { Result: "Did" or "DidNot" } } done } when before is Mode:
                return Join(before, done);
            default:
                return null;
        }
    }

    static Ability Inner(Ability ability) => ability switch
    {
        LabeledAbility x => Inner(x.Ability),
        FlavorAbility x => Inner(x.Ability),
        _ => ability,
    };

    static bool AboutTarget(Ability before, Effect said)
    {
        var targets = NodeWalker.Nodes(before).OfType<ObjectSelector>().Where(x => x.Quantifier == Quantifier.Target).Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        return NodeWalker.Nodes(said).OfType<Reference>().Any(x => x.Binding is { } binding && targets.Contains(binding));
    }

    /// <summary>What the ability's last step taps, as a later step names it; null when it isn't one the binding tells.</summary>
    static Selector Tapped(Ability ability)
    {
        static Selector Named(Selector tapped) => tapped switch
        {
            Self => tapped,
            ObjectSelector { Binding: { } binding } => new Reference(binding, "they"),
            Union union when union.Members.Select(Named).ToList() is var members && members.All(x => x is not null) => new Union(members),
            _ => null,
        };
        return NodeWalker.Nodes(ability).OfType<Tap>().LastOrDefault() is { Objects: { } objects } ? Named(objects) : null;
    }

    static Effect Then(Effect first, Effect then) => new Sequence([.. first is Sequence { Steps: var steps } ? steps : [first], .. then is Sequence { Steps: var more } ? more : [then]]);

    static Ability Join(Ability ability, Effect then) => ability switch
    {
        TriggeredAbility x => x with { Effect = Then(x.Effect, then) },
        ActivatedAbility x => x with { Effect = Then(x.Effect, then) },
        ChapterAbility x => x with { Effect = Then(x.Effect, then) },
        LoyaltyAbility x => x with { Effect = Then(x.Effect, then) },
        SpellAbility x => x with { Effect = Then(x.Effect, then) },
        Mode x => x with { Effect = Then(x.Effect, then) },
        LabeledAbility x when Join(x.Ability, then) is { } inner => x with { Ability = inner },
        FlavorAbility x when Join(x.Ability, then) is { } inner => x with { Ability = inner },
        _ => null,
    };
}
