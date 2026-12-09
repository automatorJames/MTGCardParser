namespace MTGEngine.Core;

/// <summary>
/// A damage prevention shield: "prevent the next 3 damage that would be dealt to target creature this turn",
/// "prevent all combat damage that would be dealt this turn". What it protects and whose damage it stops are either
/// fixed when it's made (the target, the chosen source) or a selector read when damage would be dealt ("creatures you
/// control"); none means any. <see cref="Remaining"/> null prevents all of it. A shield with
/// <see cref="RedirectTo"/> deals the damage it stops to that instead ("is dealt to this creature instead").
/// </summary>
public sealed record PreventionShield(
    int Id,
    PlayerId Controller,
    ObjectId? Source,
    int? Remaining,
    bool CombatOnly,
    ImmutableList<TargetRef> To,
    Selector ToSelector,
    ImmutableList<ObjectId> From,
    Selector FromSelector,
    int? ExpiresAfterTurn,
    bool OneShot = false,
    Effect Then = null,
    ImmutableList<TargetRef> RedirectTo = null,
    int AllBut = 0,
    string RedirectRule = null,
    bool Optional = false,
    Quantity Modifier = null,
    Bound Threshold = null,
    string Half = null,
    bool NoncombatOnly = false)
{
    /// <summary>Where a redirecting shield sends damage from <paramref name="source"/>: a fixed recipient, the source itself ("deals that damage to itself"), or the source's controller.</summary>
    public TargetRef? RedirectedTo(GameState state, ObjectId? source) =>
        RedirectTo is { Count: > 0 } fixedTo ? fixedTo[0]
            : RedirectRule == "Source" && source is { } self ? TargetRef.Of(self)
            : RedirectRule == "SourceController" && source is { } dealer && state.Object(dealer) is { } obj ? TargetRef.Of(obj.Controller)
            : null;

    public bool Redirects => RedirectTo is { Count: > 0 } || RedirectRule is not null;
}

public sealed partial class Game
{
    /// <summary>The redirection shields whose damage is being dealt now, so two can't send damage back and forth.</summary>
    readonly HashSet<int> _redirecting = [];

    /// <summary>
    /// How deep the damage being dealt now is inside one simultaneous damage event (one effect's damage, one combat
    /// damage step), and the "next time" shields that event has met. Such a shield applies to all of the event ("the
    /// next time damage would be dealt to this creature and/or you this turn" meets damage to both at once) and is spent
    /// when the event ends.
    /// </summary>
    int _damageEventDepth;
    readonly HashSet<int> _spentThisDamageEvent = [];

    /// <summary>Opens a simultaneous damage event, closed when the result is disposed.</summary>
    public DamageEventScope DamageEvent()
    {
        _damageEventDepth++;
        return new DamageEventScope(this);
    }

    public readonly struct DamageEventScope(Game game) : IDisposable
    {
        public void Dispose() => game.EndDamageEvent();
    }

    void EndDamageEvent()
    {
        if (--_damageEventDepth > 0)
            return;
        _damageEventDepth = 0;
        var spent = _spentThisDamageEvent.ToList();
        _spentThisDamageEvent.Clear();
        foreach (var id in spent)
            Emit(new ShieldUsed(id, int.MaxValue));
    }

    /// <summary>Uses up what a shield made by an effect prevented: its amount, or all of a "next time" one (at the end of the damage event it met).</summary>
    void UseShield(PreventionShield shield, int prevented)
    {
        if (shield.Id <= 0 || shield.Remaining is null && !shield.OneShot)
            return;
        if (shield.OneShot && _damageEventDepth > 0)
        {
            _spentThisDamageEvent.Add(shield.Id);
            if (shield.Remaining is not null && prevented > 0)
                Emit(new ShieldUsed(shield.Id, prevented));
            return;
        }
        Emit(new ShieldUsed(shield.Id, shield.OneShot ? int.MaxValue : prevented));
    }

    /// <summary>Makes the shields a prevention effect describes (two for "dealt to and dealt by").</summary>
    public void CreateShields(PreventDamage prevent, EffectContext ctx)
    {
        var amount = prevent.Amount is Special { Kind: "All" } ? (int?)null : Quantities.Evaluate(prevent.Amount, ctx);
        if (amount is null && prevent.Amount is not Special { Kind: "All" })
        {
            Skip(prevent.Amount, "prevention amount");
            return;
        }
        var until = Interpreter.UntilTurn(prevent.Duration, State);
        var expires = until is null or -1 ? State.Turn : until;
        var combat = prevent.Kind == "Combat";
        var (to, toSelector) = Fix(prevent.To, ctx, choose: false);
        var (from, fromSelector) = Fix(prevent.Source, ctx, choose: true);

        // "To any number of targets, divided as you choose": a shield for each, the amount shared out as evenly as it
        // goes, the first ones getting the remainder.
        if (prevent.Divided)
        {
            if (amount is not { } whole || to is not { Count: > 0 } sharers)
                return;
            for (var i = 0; i < sharers.Count; i++)
                if (whole / sharers.Count + (i < whole % sharers.Count ? 1 : 0) is > 0 and var share)
                    Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, share, combat, [sharers[i]], null, null, null, expires)));
            return;
        }

        Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, amount, combat, to, toSelector, from?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), fromSelector, expires)));
        if (prevent.ToAndBy)
            Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, amount, combat, null, null, to?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), toSelector, expires)));
    }

    /// <summary>
    /// Makes the shield a redirection describes: "the next 1 damage that would be dealt to target creature this turn is
    /// dealt to this creature instead", "all combat damage that would be dealt to you by unblocked creatures this turn".
    /// </summary>
    public bool CreateRedirect(RedirectDamage redirect, EffectContext ctx)
    {
        var amount = redirect.Amount is Special { Kind: "All" } ? (int?)null : Quantities.Evaluate(redirect.Amount, ctx);
        if (amount is null && redirect.Amount is not Special { Kind: "All" })
            return false;
        var to = Resolver.Targets(redirect.To, ctx);
        if (to.Count == 0)
            return true;
        var until = Interpreter.UntilTurn(redirect.Duration, State);
        var expires = until is null or -1 ? State.Turn : until;
        var (from, fromSelector) = Fix(redirect.From, ctx, choose: false);
        var (by, bySelector) = Fix(redirect.Source, ctx, choose: true);
        Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, amount, redirect.Combat, from, fromSelector,
            by?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), bySelector, expires, RedirectTo: [to[0]])));
        return true;
    }

    /// <summary>A selector as the objects and players it means now, or kept as a selector when it describes a group to be read when damage happens. "A source of your choice" is chosen now.</summary>
    (ImmutableList<TargetRef> Fixed, Selector Later) Fix(Selector selector, EffectContext ctx, bool choose)
    {
        switch (selector)
        {
            case null:
                return (null, null);
            case ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } group:
                // "Sources of the color of your choice": the color is chosen now, and the shield is for sources of that color.
                if (group.Filter?.With?.Any(x => x is OfChosen { Characteristic: "OfTheColorOfYourChoice" }) == true && ProcessChoice("Color", ctx) is { } color)
                    group = group with
                    {
                        Filter = group.Filter with
                        {
                            With = group.Filter.With.Where(x => x is not OfChosen { Characteristic: "OfTheColorOfYourChoice" }).ToList(),
                            Qualifiers = [.. group.Filter.Qualifiers ?? [], new Qualifier(color, Vocabulary: "ManaColor")],
                        },
                    };
                return (null, group);
            case PlayerSelector { Kind: PlayerKind.Players or PlayerKind.EachPlayer or PlayerKind.AnyPlayer } players:
                return (null, players);
            case ObjectSelector { Quantifier: Quantifier.Any } any when choose:
            {
                var candidates = State.Objects.Values
                    .Where(x => x.Zone is Zone.Battlefield or Zone.Stack && Filters.Matches(State, any.Filter with { Zone = null }, x with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx))
                    .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                if (candidates.Count == 0)
                    return ([], null);
                // Named as a target so agents treat the choice as a hostile one: the source whose damage is being stopped or sent back.
                var picked = Decide(new ChooseTargets(ctx.Controller, "Choose a target source", candidates, 1, 1)).Targets?.FirstOrDefault(candidates.Contains) ?? candidates[0];
                return ([picked], null);
            }
            default:
                return (Resolver.Targets(selector, ctx), null);
        }
    }

    /// <summary>The damage left after prevention shields and static prevention abilities: what would be dealt by <paramref name="source"/> to <paramref name="target"/>.</summary>
    /// <summary>
    /// Whether damage from <paramref name="source"/> can't be prevented: by an effect this turn ("damage can't be prevented
    /// this turn"), or because the source is a spell whose text says its damage can't be ("the damage can't be prevented").
    /// </summary>
    bool IsUnpreventable(ObjectId? source, bool combat)
    {
        var dealer = source is { } id ? State.Object(id) : null;
        if (dealer is not null && dealer.Card.Abilities.Any(x => CardDefinition.Unwrap(x) is SpellAbility { Effect: DamageCantBePrevented { Source: null, Duration: null, Which: null or "The" } }
            || CardDefinition.Unwrap(x) is EffectLine { Effect: DamageCantBePrevented { Source: null, Duration: null, Which: null or "The" } }))
            return true;
        if (dealer is { Zone: Zone.Stack } && OwnRuleUnderCondition(dealer, x => x is DamageCantBePrevented { Source: null, Duration: null, Which: null or "The" }))
            return true;
        foreach (var (effect, _, holder) in Characteristics.StaticEffects(State))
            if (effect is DamageCantBePrevented { Duration: null } standing && (standing.Which != "Combat" || combat))
                switch (standing.Source)
                {
                    case null:
                        return true;
                    case Self when source == holder.Id:
                        return true;
                    case ObjectSelector objects when dealer is not null && Filters.Matches(State, objects.Filter ?? new ObjectFilter(), dealer, holder.Controller, holder.Id, objects.Other ? holder.Id : null):
                        return true;
                }
        foreach (var entry in State.UnpreventableList)
        {
            if (entry.CombatOnly && !combat)
                continue;
            switch (entry.Source)
            {
                case null:
                    return true;
                case Self when entry.Holder is { } holder && source == holder:
                    return true;
                case ObjectSelector objects when dealer is not null && Filters.Matches(State, objects.Filter ?? new ObjectFilter(), dealer, entry.Controller, entry.Holder, objects.Other ? entry.Holder : null):
                    return true;
            }
        }
        return false;
    }

    int Prevent(ObjectId? source, TargetRef target, int amount, bool combat)
    {
        if (IsUnpreventable(source, combat))
            return amount;
        // Protection: damage from what a permanent has protection from is prevented.
        if (target.IsObject && State.Object(target.Object.Value) is { } victim && source is { } from && State.Object(from) is { } dealer
            && Keywords.ProtectedFrom(State, victim, Characteristics.Of(State, victim), dealer))
        {
            Emit(new DamagePrevented(source, target, amount));
            return 0;
        }
        // A player's protection: "you have protection from the chosen card name", "from each of your opponents".
        if (target.IsPlayer && source is { } origin && State.Object(origin) is { } harmful && PlayerProtectedFrom(State, target.Player.Value, harmful))
        {
            Emit(new DamagePrevented(source, target, amount));
            return 0;
        }
        var redirected = new List<(TargetRef To, int Amount, int Shield)>();
        // Shields set up by effects first (they can be used up), then those permanents state.
        foreach (var shield in State.ShieldList.ToList().Concat(StaticShields()).Concat(ReplacementShields()))
        {
            if (amount <= 0)
                break;
            // A damage modifier rides on a shield but isn't prevention (see Modify).
            if (shield.Modifier is not null || !Applies(shield, source, target, combat))
                continue;
            TargetRef? instead = null;
            if (shield.Redirects)
            {
                instead = shield.RedirectedTo(State, source);
                // Damage isn't redirected to what it would already be dealt to, to a permanent that's gone, or by a shield that already redirected it.
                if (instead is not { } to || _redirecting.Contains(shield.Id) || to == target || to.IsObject && State.Object(to.Object.Value) is not { Zone: Zone.Battlefield })
                    continue;
            }
            // "Prevent all but 1 of that damage."
            // "If a source would deal 3 or less damage to this creature": only damage of that size.
            if (shield.Threshold is not null && !MeetsThreshold(shield.Threshold, amount))
                continue;
            // "Prevent half that damage, rounded up"; "prevent all but 1 of that damage".
            var prevented = shield.Half is { } half ? (half == "Up" ? (amount + 1) / 2 : amount / 2)
                : shield.AllBut > 0 ? Math.Max(0, amount - shield.AllBut) : shield.Remaining is { } remaining ? Math.Min(remaining, amount) : amount;
            if (prevented <= 0)
            {
                // "The next time … prevent half that damage, rounded down" meeting 1 damage prevents none of it, and is spent all the same.
                if (shield.OneShot && shield.Half is not null)
                    UseShield(shield, 0);
                continue;
            }
            // "You may have that damage dealt to you instead", "you may prevent x of that damage".
            if (shield.Optional && !Decide(new YesNo(shield.Controller, instead is null ? $"Prevent {prevented} damage to {target}?" : $"Have {prevented} damage to {target} dealt to {instead} instead?")).Yes)
                continue;
            amount -= prevented;
            if (instead is { } redirectTo)
                redirected.Add((redirectTo, prevented, shield.Id));
            else
                Emit(new DamagePrevented(source, target, prevented));
            UseShield(shield, prevented);
            AfterPreventing(shield, target, prevented);
        }

        foreach (var (to, dealt, shieldId) in redirected)
        {
            _redirecting.Add(shieldId);
            try { DealDamage(source, to, dealt, combat); }
            finally { _redirecting.Remove(shieldId); }
        }
        return amount;
    }

    /// <summary>What a replacement does besides preventing: "prevent that damage. remove a +1/+1 counter from this creature".</summary>
    void AfterPreventing(PreventionShield shield, TargetRef target, int prevented)
    {
        if (shield.Then is not { } then)
            return;
        var ctx = new EffectContext(this, shield.Controller, shield.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Last: [target], LastAmount: prevented);
        Interpreter.Execute(then, ctx);
    }

    /// <summary>Prevention stated by static abilities on the battlefield ("prevent all damage that would be dealt to this creature by artifact creatures").</summary>
    IEnumerable<PreventionShield> StaticShields()
    {
        foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
            if (effect is PreventDamage { Duration: null } prevent && prevent.Amount is Special { Kind: "All" } or Fixed)
            {
                var amount = prevent.Amount is Fixed fixedAmount ? fixedAmount.Value : (int?)null;
                ImmutableList<TargetRef> FixedOf(Selector selector) =>
                    selector switch
                    {
                        Self => [TargetRef.Of(source.Id)],
                        ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedTo is { } host => [TargetRef.Of(host)],
                        PlayerSelector { Kind: PlayerKind.You } => [TargetRef.Of(source.Controller)],
                        _ => null,
                    };
                Selector Later(Selector selector) => FixedOf(selector) is null ? selector : null;
                var to = FixedOf(prevent.To);
                var shield = new PreventionShield(0, source.Controller, source.Id, amount, prevent.Kind == "Combat", to, Later(prevent.To), FixedOf(prevent.Source)?.Select(x => x.Object ?? default).ToImmutableList(), Later(prevent.Source), null);
                yield return shield;
                if (prevent.ToAndBy)
                    yield return shield with { To = null, ToSelector = null, From = to?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), FromSelector = Later(prevent.To) };
            }
            // "All damage that would be dealt to you is dealt to enchanted creature instead", "… to you and other permanents you control is dealt to this creature instead".
            else if (effect is RedirectDamage { Duration: null } redirect && redirect.Amount is Special { Kind: "All" } or Fixed)
            {
                ImmutableList<TargetRef> FixedOf(Selector selector) =>
                    selector switch
                    {
                        Self => [TargetRef.Of(source.Id)],
                        ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedTo is { } host => [TargetRef.Of(host)],
                        PlayerSelector { Kind: PlayerKind.You } => [TargetRef.Of(source.Controller)],
                        // "… dealt to enchanted creature is dealt to its controller instead": whoever controls what it's on.
                        PlayerSelector { Kind: PlayerKind.ControllerOf } when source.AttachedTo is { } held && State.Object(held) is { } holder => [TargetRef.Of(holder.Controller)],
                        _ => null,
                    };
                if (FixedOf(redirect.To) is not { } destination)
                    continue;
                var amount = redirect.Amount is Fixed fixedAmount ? fixedAmount.Value : (int?)null;
                var from = FixedOf(redirect.From);
                yield return new PreventionShield(0, source.Controller, source.Id, amount, redirect.Combat, from, from is null ? redirect.From : null, null, redirect.Source, null, RedirectTo: destination);
            }
    }

    bool Applies(PreventionShield shield, ObjectId? source, TargetRef target, bool combat)
    {
        if (shield.CombatOnly && !combat || shield.NoncombatOnly && combat || shield.ExpiresAfterTurn is { } until && until < State.Turn)
            return false;
        if (shield.To is { } to && !to.Contains(target))
            return false;
        if (shield.ToSelector is { } toSelector && !Means(toSelector, target, shield))
            return false;
        if (shield.From is { } from && (source is not { } dealer || !from.Contains(dealer)))
            return false;
        if (shield.FromSelector is { } fromSelector && (source is not { } by || !Means(fromSelector, TargetRef.Of(by), shield)))
            return false;
        return true;
    }

    /// <summary>Whether a selector kept for later means <paramref name="target"/> now, read from the shield's controller and source.</summary>
    bool Means(Selector selector, TargetRef target, PreventionShield shield)
    {
        switch (selector)
        {
            case PlayerSelector players:
                return target.IsPlayer && (players.Kind is PlayerKind.Players or PlayerKind.EachPlayer or PlayerKind.AnyPlayer || Resolver.Players(State, players, shield.Controller, shield.Source).Contains(target.Player.Value));
            case ObjectSelector objects when target.IsObject && State.Object(target.Object.Value) is { } obj:
                return Filters.Matches(State, objects.Filter, obj, shield.Controller, shield.Source, objects.Other ? shield.Source : null);
            case Union union:
                return union.Members.Any(x => Means(x, target, shield));
            default:
                return false;
        }
    }
}
