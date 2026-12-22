using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "III — Whenever an Assassin you control attacks this turn, put a +1/+1 counter on it" (The Revelations of Ezio), "[−2]: Whenever
/// one or more nontoken creatures attack this turn, …" (Basri Ket): "whenever" is every time for as long as the turn lasts, where a
/// delayed trigger alone answers once ("when that creature dies this turn"). What a later sentence says of what the trigger was about
/// or did is the trigger's too: "whenever a creature you control attacks alone this turn, put three +1/+1 counters on it. It gains
/// trample …" (The Last Ronin), "whenever a creature you control dies, exile the top card of your library. You may play it …" (Waltz of Rage).
/// </summary>
public static class WheneverThisTurn
{
    static readonly Regex _whenever = new(@"\bwhenever\b[^.]*\bthis turn\b|\buntil end of turn, whenever\b|\bthis turn, whenever\b", RegexOptions.IgnoreCase);
    static readonly Regex _aside = new(@"\([^()]*\)");

    /// <summary><paramref name="merge"/> is whether a sentence that lowered as an ability of its own may be joined to the one before it.</summary>
    public static List<Ability> Restore(List<Ability> abilities, string text, bool merge)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        // With no sentence after the trigger's, whatever follows it is the rest of its sentence ("draw two cards, then discard a card").
        var said = _aside.Replace(text, "").Trim();
        // (Said in reminder text alone, it's no trigger of the line's.)
        if (_whenever.Matches(said) is not { Count: > 0 } triggers)
            return abilities;
        var last = triggers[^1].Index;
        var ends = said.IndexOf(". ", last, StringComparison.Ordinal) < 0;
        var result = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence { Steps: { } steps } ? Joined(steps.Select(Lasts).ToList(), ends) is var joined && Same(joined, steps) ? node : One(joined) : node)).ToList();
        result = result.Select(ability => ability switch
        {
            SpellAbility { Effect: { } effect } spell when !ReferenceEquals(Lasts(effect), effect) => spell with { Effect = Lasts(effect) },
            ChapterAbility { Effect: { } effect } chapter when !ReferenceEquals(Lasts(effect), effect) => chapter with { Effect = Lasts(effect) },
            LoyaltyAbility { Effect: { } effect } loyalty when !ReferenceEquals(Lasts(effect), effect) => loyalty with { Effect = Lasts(effect) },
            _ => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ActivatedAbility { Effect: { } effect } activated && !ReferenceEquals(Lasts(effect), effect) ? activated with { Effect = Lasts(effect) } : node),
        }).ToList();
        if (merge)
            for (var i = result.Count - 1; i > 0; i--)
                if (result[i] is SpellAbility { Effect: { } after } && result[i - 1] is SpellAbility { Effect: Lasting { Effect: Delayed set } lasting } before && Continues(after, set))
                {
                    result[i - 1] = before with { Effect = lasting with { Effect = set with { Effect = Then(set.Effect, after) } } };
                    result.RemoveAt(i);
                }
        return result;
    }

    static bool Same(List<Effect> joined, IReadOnlyList<Effect> steps) => joined.Count == steps.Count && joined.Zip(steps).All(x => ReferenceEquals(x.First, x.Second));

    static Effect One(List<Effect> steps) => steps is [var only] ? only : new Sequence(steps);

    /// <summary>A delayed trigger for the turn as one that lasts the turn; also behind "if this spell was kicked, …".</summary>
    static Effect Lasts(Effect effect) => effect switch
    {
        Delayed { When: ObjectEvent { Only: "ThisTurn", Subject: not ObjectSelector { Quantifier: Quantifier.Those } } when } delayed => new Lasting(delayed with { When = when with { Only = null } }, new ThisTurn()),
        // "Whenever you cast a spell this turn" read as playing one card.
        Delayed { When: EffectEvent { Effect: PlayCard { Player: PlayerSelector { Kind: PlayerKind.You } caster, Duration: ThisTurn, From: null, Card: ObjectSelector { Filter.Kinds: [{ Value: "Spell" }] } spell } } } delayed
            => new Lasting(delayed with { When = new SpellCastEvent(caster, spell with { Quantifier = Quantifier.Any, Count = null }) }, new ThisTurn()),
        Conditional { Then: { } then } conditional when Lasts(then) is var lasts && !ReferenceEquals(lasts, then) => conditional with { Then = lasts },
        _ => effect,
    };

    static List<Effect> Joined(List<Effect> steps, bool ends)
    {
        for (var i = steps.Count - 1; i > 0; i--)
            if (steps[i - 1] is Lasting { Effect: Delayed set } lasting && (ends || Continues(steps[i], set)))
            {
                // (Later steps first: each joins the trigger once the one before it does.)
                steps[i - 1] = lasting with { Effect = set with { Effect = Then(set.Effect, steps[i]) } };
                steps.RemoveAt(i);
                i = Math.Min(i + 1, steps.Count);
            }
        return steps;
    }

    static Effect Then(Effect first, Effect after) =>
        new Sequence([.. first is Sequence { Steps: var done } ? done : [first], .. after is Sequence { Steps: var next } ? next : [after]]);

    /// <summary>Whether a step is about what the trigger answers to, the copy it makes or the card it turns up.</summary>
    static bool Continues(Effect step, Delayed set)
    {
        var named = NodeWalker.Nodes(set.When).OfType<ObjectSelector>().Where(x => x.Quantifier != Quantifier.Target).Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        var nodes = NodeWalker.Nodes(step).ToList();
        var does = NodeWalker.Nodes(set.Effect).ToList();
        return nodes.Any(x => x is Reference { Binding: { } binding } && named.Contains(binding))
            || nodes.Any(x => x is ChangeTargets) && does.Any(x => x is CopySpell)
            || nodes.Any(x => x is PlayCard { Card: ObjectSelector { Quantifier: Quantifier.Those } }) && does.Any(x => x is Exile or Reveal);
    }
}

/// <summary>
/// "It deals 1 damage to the player or planeswalker it's attacking" (Fathom Fleet Swordjack): what the attacker attacks, where the
/// defending player alone was read, who took the damage meant for a planeswalker.
/// </summary>
public static class WhatItAttacks
{
    static readonly Regex _said = new(@"\bto the player or planeswalker (it's|that creature is) attacking\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        string.IsNullOrEmpty(text) || !_said.IsMatch(text) ? abilities : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is TriggeredAbility { Trigger: { } trigger, Effect: { } effect } triggered && Attacker(trigger) is { } attacker
                ? triggered with { Effect = (Effect)SelfReferenceRepair.Rewrite(effect, x => x is DamagePortion { To: PlayerSelector { Kind: PlayerKind.DefendingPlayer } } portion ? portion with { To = new AttackedBy(attacker) } : x) }
                : node)).ToList();

    static Selector Attacker(Event trigger) => trigger switch
    {
        ObjectEvent { Subject: Self } => new Self(),
        ObjectEvent { Subject: ObjectSelector { Binding: { } binding } } => new Reference(binding, "it"),
        CombatEncounterEvent { Subject: Self } => new Self(),
        _ => null,
    };
}
