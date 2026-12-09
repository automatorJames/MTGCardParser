namespace MTGEngine.Core;

/// <summary>
/// A replacement said after the step it's about, as a sentence of its own on the same line:
/// <list type="bullet">
/// <item>"Counter target spell unless its controller pays {x}. If that spell is countered this way, exile it instead of
/// putting it into its owner's graveyard." It replaces the countering's move to the graveyard (701.6a), so it has to be
/// in place when the spell is countered, not set up after: it becomes where the countering puts the spell, as "put it on
/// top of its owner's library instead" already is. Said of a mode, the fold also keeps the bullet one ability, so the
/// modes after it stay modes.</item>
/// <item>"{2}{b}{b}, {t}: Return target creature card from your graveyard to the battlefield. … If it would leave the
/// battlefield, exile it instead of putting it anywhere else." On a permanent the sentence had been a standing rule of
/// the permanent about no object; it's a step of the ability, setting the replacement up for what the ability returned
/// (or the target it names).</item>
/// </list>
/// </summary>
public static class ReplacementRiders
{
    public static LineRules Fold(LineRules line)
    {
        if (line.Abilities is not { Count: > 1 } abilities)
            return line;
        List<Ability> list = null;
        for (var i = 1; i < (list ?? abilities).Count; i++)
        {
            var current = list ?? abilities;
            var folded = Destination(current[i]) is { } instead ? Countering(current[i - 1], instead.Spell, instead.To)
                : Rider(current[i]) is { } rider ? WithRider(current[i - 1], rider)
                : null;
            if (folded is null)
                continue;
            list ??= current.ToList();
            list[i - 1] = folded;
            list.RemoveAt(i);
            i--;
        }
        return list is null ? line : line with { Abilities = list };
    }

    /// <summary>"If that spell is countered this way, exile it [with three time counters on it] instead": where it goes, and the spell "it" names.</summary>
    static (ZoneRef To, string Spell)? Destination(Ability ability) =>
        ability is ReplacementAbility
        {
            Effect: Replacement
            {
                Would: ObjectEvent { Events: ["Countered"], Subject: Reference { Binding: null } },
                Instead: Exile { Objects: Reference { Binding: var spell }, Until: null, Manner: null } exile,
                Duration: null,
            },
        }
            ? (new ZoneRef(nameof(Zone.Exile), WithCounters: exile.WithCounters), spell)
            : null;

    /// <summary>The ability with its countering of <paramref name="spell"/> putting the spell <paramref name="to"/>; null when it counters nothing that way.</summary>
    static Ability Countering(Ability ability, string spell, ZoneRef to)
    {
        Effect Put(Effect effect) =>
            effect switch
            {
                CounterSpell { To: null, Objects: ObjectSelector { Binding: var bound } } counter when spell is null || bound == spell => counter with { To = to },
                // "Counter target spell unless its controller pays {x}."
                UnlessPaid { Effect: var countered } unless when Put(countered) is { } put => unless with { Effect = put },
                Sequence { Steps: [.., var last] } steps when Put(last) is { } put => new Sequence([.. steps.Steps.Take(steps.Steps.Count - 1), put]),
                _ => null,
            };
        return ability switch
        {
            SpellAbility own when Put(own.Effect) is { } put => own with { Effect = put },
            Mode mode when Put(mode.Effect) is { } put => mode with { Effect = put },
            TriggeredAbility triggered when Put(triggered.Effect) is { } put => triggered with { Effect = put },
            ActivatedAbility activated when Put(activated.Effect) is { } put => activated with { Effect = put },
            _ => null,
        };
    }

    /// <summary>
    /// "If that creature would die this turn, exile it instead", "if it would leave the battlefield, exile it instead": a
    /// replacement of a permanent leaving, about what the step before named. (Not "if that spell would be put into your
    /// graveyard": a spell cast later is another object than the card named now.)
    /// </summary>
    static Replacement Rider(Ability ability) =>
        ability is ReplacementAbility { Effect: Replacement { Would: ObjectEvent { Subject: Reference, Events: [var leaves] } } replacement }
        && leaves is "Die" or "Dies" or "LeaveTheBattlefield" or "LeavesTheBattlefield" && Game.ZoneReplacementOf(replacement) is not null
            ? replacement
            : null;

    static readonly ObjectSelector _thoseMoved = new(Quantifier.Those, new ObjectFilter());

    /// <summary>
    /// An activated, triggered or loyalty ability with the replacement set up as it names the object: after its last step
    /// where "that creature" is its target, else right after the step that returns the creature to the battlefield ("return
    /// target creature card … to the battlefield. … if it would leave the battlefield"), for what that step moved. Null
    /// when it names no such object, and the sentence stays as it was.
    /// </summary>
    static Ability WithRider(Ability ability, Replacement rider)
    {
        var bound = ((ObjectEvent)rider.Would).Subject is Reference { Binding: { } binding } && MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<ObjectSelector>().Any(x => x.Binding == binding);
        var forMoved = rider with { Would = ((ObjectEvent)rider.Would) with { Subject = _thoseMoved } };
        Effect Then(Effect effect) =>
            bound ? effect is Sequence { Steps: var steps } ? new Sequence([.. steps, rider]) : new Sequence([effect, rider])
                : AfterReturn(effect, forMoved);
        return ability switch
        {
            ActivatedAbility activated when Then(activated.Effect) is { } effect => activated with { Effect = effect },
            TriggeredAbility triggered when Then(triggered.Effect) is { } effect => triggered with { Effect = effect },
            LoyaltyAbility loyalty when Then(loyalty.Effect) is { } effect => loyalty with { Effect = effect },
            LabeledAbility labeled when WithRider(labeled.Ability, rider) is { } inner => labeled with { Ability = inner },
            FlavorAbility flavor when WithRider(flavor.Ability, rider) is { } inner => flavor with { Ability = inner },
            _ => null,
        };
    }

    /// <summary><paramref name="effect"/> with <paramref name="step"/> right after its first move onto the battlefield; null when it has none.</summary>
    static Effect AfterReturn(Effect effect, Effect step)
    {
        switch (effect)
        {
            case ChangeZone { To.Zone: nameof(Zone.Battlefield) } returned:
                return new Sequence([returned, step]);
            case Sequence { Steps: var steps }:
                for (var i = 0; i < steps.Count; i++)
                    if (steps[i] is ChangeZone { To.Zone: nameof(Zone.Battlefield) })
                        return new Sequence([.. steps.Take(i + 1), step, .. steps.Skip(i + 1)]);
                    else if (AfterReturn(steps[i], step) is { } inner)
                        return new Sequence([.. steps.Take(i), inner, .. steps.Skip(i + 1)]);
                return null;
            case Conditional { Then: { } then } conditional when AfterReturn(then, step) is { } inner:
                return conditional with { Then = inner };
            case WhenDone done when AfterReturn(done.Effect, step) is { } inner:
                return done with { Effect = inner };
            case Optional optional when AfterReturn(optional.Effect, step) is { } inner:
                return optional with { Effect = inner };
            default:
                return null;
        }
    }
}
