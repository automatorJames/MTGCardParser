using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "You may pay {R}. If you do, create a token that's a copy of that creature. That token gains haste. Exile it at the beginning of the
/// next end step" (Flameshadow Conjuring), "when you do, put a +1/+1 counter on target creature. It gains trample …" (Inti): a sentence
/// that goes on about what an "if" or a "when you do" just made, moved or chose is said under it too. Left beside it, it's done whether or
/// not that happened, to whatever "it" was before, and for a "when you do" before its target is chosen.
/// Only what fits the act before it goes in: "if it's a land card, you gain 1 life. Put that card into your hand" is always done.
/// </summary>
public static class UnderTheSameIf
{
    public static List<Ability> Restore(List<Ability> abilities, bool merge)
    {
        var result = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: { Count: > 1 } steps } && Joined(steps) is { } joined ? joined : node)).ToList();
        if (merge)
            for (var i = 1; i < result.Count; i++)
                if (result[i - 1] is SpellAbility or EffectLine && EffectOf(result[i - 1]) is { } before && EffectOf(result[i]) is { } after && Joined([before, .. after is Sequence { Steps: { } steps } ? steps : [after]]) is { } joined)
                {
                    result[i - 1] = result[i - 1] is EffectLine line ? line with { Effect = joined } : new SpellAbility(joined);
                    result.RemoveAt(i--);
                }
        return result;
    }

    /// <summary>What a sentence of a spell does ("they become 3/3 green creatures" is read as a static).</summary>
    static Effect EffectOf(Ability ability) => ability switch
    {
        SpellAbility spell => spell.Effect,
        EffectLine line => line.Effect,
        StaticAbility { Effect: Animate } fixedly => fixedly.Effect,
        _ => null,
    };

    /// <summary>The steps with those said under an "if" taken into it, or null when there are none.</summary>
    static Effect Joined(IReadOnlyList<Effect> steps)
    {
        List<Effect> joined = [];
        var any = false;
        foreach (var step in steps)
            if (joined.Count > 0 && Under(joined[^1]) is { } under && GoesOn(Last(under), step))
            {
                joined[^1] = Taking(joined[^1], Then(under, step));
                any = true;
            }
            else
                joined.Add(step);
        return !any ? null : joined is [var only] ? only : new Sequence(joined);
    }

    static Effect Under(Effect step) => step switch
    {
        Conditional { Else: null } asked => asked.Then,
        // "When you do, if it has four or more quest counters on it, put a +1/+1 counter on target creature you control. It gains trample …" (Earthbender Ascension).
        WhenDone { Effect: Conditional { Else: null } asked } => asked.Then,
        WhenDone done => done.Effect,
        _ => null,
    };

    /// <summary>The step with <paramref name="inner"/> for what was <see cref="Under"/> it.</summary>
    static Effect Taking(Effect step, Effect inner) => step switch
    {
        Conditional asked => asked with { Then = inner },
        WhenDone { Effect: Conditional { Else: null } asked } done => done with { Effect = asked with { Then = inner } },
        WhenDone done => done with { Effect = inner },
        _ => step,
    };

    static Effect Then(Effect first, Effect then) => new Sequence([.. first is Sequence { Steps: { } steps } ? steps : [first], .. then is Sequence { Steps: { } more } ? more : [then]]);

    static Effect Last(Effect effect) => effect switch
    {
        Sequence { Steps: { Count: > 0 } steps } => Last(steps[^1]),
        Optional optional => Last(optional.Effect),
        _ => effect,
    };

    static bool GoesOn(Effect act, Effect next) => (act, next) switch
    {
        (_, Sequence { Steps: { Count: > 0 } steps }) => GoesOn(act, steps[0]),
        // "If the exiled card is a god card, search its controller's graveyard, hand, and library …. Then that player shuffles" (Deicide).
        (SearchLibrary, Shuffle { Player: not (null or PlayerSelector { Kind: PlayerKind.You }) }) => true,
        // "Untap that creature. It gains haste.", "it gains haste. Exile it at the beginning of the next end step.": on about the same one.
        (GainControl, Untap untap) => Named(untap.Objects),
        (CreateTokens or ChangeZone { To.Zone: "Battlefield" } or GainControl or Untap or PutCounters or Pump or BecomesAspect or Animate, _) when Changes(next) => true,
        (CreateTokens or ChangeZone { To.Zone: "Battlefield" } or Pump or GrantAbility or BecomesAspect or Animate, Delayed { When: PhaseEvent, Effect: Exile { Objects: var gone } }) => Named(gone),
        (CreateTokens or ChangeZone { To.Zone: "Battlefield" } or Pump or GrantAbility or BecomesAspect or Animate, Delayed { When: PhaseEvent, Effect: Sacrifice { Objects: var gone } }) => Named(gone),
        (Exile, Delayed { When: PhaseEvent, Effect: ChangeZone back }) => Named(back.Objects),
        (Exile or RevealUntil, _) when Permits(next) => true,
        (Exile, CopySpell copy) => Named(copy.Spell),
        (RevealUntil, ChangeZone found) => Named(found.Objects),
        // "If you do, reveal the top card of your library. If it's a Goblin permanent card, put it onto the battlefield. Otherwise, …"
        // (Skirk Drill Sergeant): with nothing revealed there is nothing to ask about.
        (Reveal or LookAt { AnyTime: false }, Conditional { If: IsKind { Object: ObjectSelector { Quantifier: Quantifier.Those } } }) => true,
        (Conditional { If: IsKind { Object: ObjectSelector { Quantifier: Quantifier.Those } }, Else: null }, Otherwise) => true,
        (CopySpell or Delayed { Effect: CopySpell }, Optional { Effect: ChangeTargets again }) => Named(again.Spell),
        (CopySpell, _) when Permits(next) => true,
        (Destroy, CantBeRegenerated lasting) => Named(lasting.Objects),
        (Tap, DoesntUntap held) => Named(held.Objects),
        // "If you lose the flip, choose one of your opponents. That player gains control of this enchantment" (Goblin Festival).
        (ChooseEffect, GainControl { Player: Reference }) => true,
        // "If you do, double target creature's power until end of turn. That creature must be blocked this combat if able" (Neyith of the Dire Hunt).
        (DoubleStats, MustBeBlocked must) => Named(must.Objects),
        // "If you do, choose a land you control. Then search your library for up to two basic land cards which have the same name as the chosen
        // land, …, then shuffle" (Canoptek Wraith): it was searched and shuffled for nothing.
        (ChooseEffect { From: [ObjectSelector { Binding: { } chosen }] }, SearchLibrary search) => NodeWalker.Nodes(search).Any(x => x is Reference { Binding: var about } && about == chosen),
        _ => false,
    };

    static bool Changes(Effect next) => next switch
    {
        Pump pump => Named(pump.Objects),
        GrantAbility grant => Named(grant.Objects),
        Animate animate => Named(animate.Objects),
        BecomesAspect becomes => Named(becomes.Objects),
        _ => false,
    };

    static bool Permits(Effect next) => next switch
    {
        Optional optional => Permits(optional.Effect),
        Lasting lasting => Permits(lasting.Effect),
        PlayCard play => Named(play.Card),
        _ => false,
    };

    /// <summary>"It", "that creature", "those tokens".</summary>
    static bool Named(Selector objects) => objects is Reference or ObjectSelector { Quantifier: Quantifier.Those };
}
