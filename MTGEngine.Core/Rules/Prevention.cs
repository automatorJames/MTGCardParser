namespace MTGEngine.Core;

/// <summary>
/// A damage prevention shield: "prevent the next 3 damage that would be dealt to target creature this turn",
/// "prevent all combat damage that would be dealt this turn". What it protects and whose damage it stops are either
/// fixed when it's made (the target, the chosen source) or a selector read when damage would be dealt ("creatures you
/// control"); none means any. <see cref="Remaining"/> null prevents all of it. A shield with
/// <see cref="RedirectTo"/> deals the damage it stops to that instead ("is dealt to this creature instead"). A shield a
/// permanent states may hold only under a condition (<see cref="Holds"/>: "while it has a +1/+1 counter on it"), and
/// <see cref="Origin"/> is the ability it comes from, so it's known as the same one from one damage to the next. A
/// <see cref="ThisCombat"/> shield ends with the combat it was made in.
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
    bool NoncombatOnly = false,
    Condition Holds = null,
    IrNode Origin = null,
    bool ThisCombat = false,
    bool KeepDamage = false,
    bool ByTargeting = false)
{
    /// <summary>What <see cref="Then"/> names that was settled as the shield was made: the targets chosen for it, "that creature".</summary>
    public ImmutableDictionary<string, ImmutableList<TargetRef>> Held { get; init; }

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
    /// <summary>The question for the affected player (or the affected permanent's controller) when several replacement and prevention effects would apply to damage (rule 616.1).</summary>
    public const string DamageOrderPrompt = "Apply which effect to the damage first?";

    /// <summary>The redirection shields whose damage is being dealt now, so two can't send damage back and forth.</summary>
    readonly HashSet<int> _redirecting = [];

    /// <summary>
    /// How deep the damage being dealt now is inside one simultaneous damage event (one effect's damage, one combat
    /// damage step), and the "next time" shields that event has met. Such a shield applies to all of the event ("the
    /// next time damage would be dealt to this creature and/or you this turn" meets damage to both at once) and is spent
    /// when the event ends.
    /// </summary>
    int _damageEventDepth;

    /// <summary>Which damage event is open now: the same number on all damage dealt at one time (<see cref="DamageDealt.Together"/>).</summary>
    int _damageEventNumber;

    readonly HashSet<int> _spentThisDamageEvent = [];

    /// <summary>
    /// The shields that have applied to a recipient in the damage event open now, with the damage they prevented. A
    /// replacement applies once to all of the event's damage to that recipient: "if damage would be dealt to this
    /// creature while it has a +1/+1 counter on it, prevent that damage and remove a +1/+1 counter" meeting two blockers'
    /// damage prevents both and removes one counter. What it does besides preventing is done as the event ends.
    /// </summary>
    readonly Dictionary<(int Id, ObjectId? Source, IrNode Origin, TargetRef Target), (PreventionShield Shield, int Prevented, ObjectId? Dealer)> _appliedThisDamageEvent = [];

    /// <summary>What a "to you and/or one or more creatures you control, prevent x of that damage" has prevented of each source's damage in the event open now, whoever it was dealt to.</summary>
    readonly Dictionary<(ObjectId? Shield, IrNode Origin, ObjectId Dealer), int> _sharedThisDamageEvent = [];

    static bool SharedAmongRecipients(PreventionShield shield) => shield is { ToSelector: Union { Conjunction: Connective.AndOr }, Remaining: not null, Id: 0 };

    static (int, ObjectId?, IrNode, TargetRef) KeyOf(PreventionShield shield, TargetRef target) => (shield.Id, shield.Source, shield.Origin, target);

    /// <summary>Opens a simultaneous damage event, closed when the result is disposed.</summary>
    public DamageEventScope DamageEvent()
    {
        if (_damageEventDepth++ == 0)
            _damageEventNumber++;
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
        var applied = _appliedThisDamageEvent.ToList();
        _appliedThisDamageEvent.Clear();
        _sharedThisDamageEvent.Clear();
        foreach (var id in spent)
            Emit(new ShieldUsed(id, int.MaxValue));
        foreach (var (key, (shield, prevented, dealer)) in applied)
            if (prevented > 0)
                AfterPreventing(shield, key.Target, prevented, dealer);
    }

    /// <summary>
    /// Whether a shield applies to a damage event as a whole rather than to each source's damage in it: "if damage would be
    /// dealt to this creature" names no source, so two blockers' damage is one thing it replaces; "if a source would deal
    /// damage to you, prevent 1 of that damage" applies to each source's.
    /// </summary>
    static bool EventWide(PreventionShield shield) => shield.From is null && shield.FromSelector is null && !AboutTheDealer(shield);

    /// <summary>"If damage from a creature source is prevented this way, … deals that much damage to that creature" (Comeuppance): what follows is about each source.</summary>
    static bool AboutTheDealer(PreventionShield shield) => shield.Then is { } then && MTGRulesIR.Lowering.NodeWalker.Nodes(then).Any(x => x is Reference { Binding: DealerBinding });

    /// <summary>What dealt the damage a shield prevented, in what the shield then does.</summary>
    public const string DealerBinding = "#dealer";

    /// <summary>Notes what a shield prevented: done with at once outside a damage event or for one source's damage, else added to what it prevented in the event open now.</summary>
    void Prevented(PreventionShield shield, TargetRef target, int prevented, ObjectId? dealer = null)
    {
        if (_damageEventDepth <= 0 || !EventWide(shield))
        {
            AfterPreventing(shield, target, prevented, dealer);
            return;
        }
        var key = KeyOf(shield, target);
        _appliedThisDamageEvent[key] = _appliedThisDamageEvent.TryGetValue(key, out var before) ? (before.Shield, before.Prevented + prevented, dealer ?? before.Dealer) : (shield, prevented, dealer);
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
        var until = Interpreter.UntilTurn(prevent.Duration, State, ctx.Controller);
        // "For as long as this saga remains on the battlefield" (Old Fat Spider Can't See Me): asked as the damage would be dealt.
        var asLong = prevent.Duration is While { Condition: Did { Effect: Remains { Objects: Self, State: "OnTheBattlefield" } } remains } ? remains : null;
        var expires = asLong is not null ? null : until is null or -1 ? State.Turn : until;
        var combat = prevent.Kind == "Combat";
        var noncombat = prevent.Kind == "Noncombat";
        // "If a spell or ability that targets that creature would cause a source to deal damage to that creature, prevent that damage."
        var byTargeting = prevent.Kind == "ByTargeting";
        // "Prevent all combat damage that would be dealt to and dealt by that creature this combat."
        var thisCombat = prevent.Duration is ThisTurn { Period: "Combat" };
        var (to, toSelector) = Fix(prevent.To, ctx, choose: false);
        var (from, fromSelector) = Fix(prevent.Source, ctx, choose: true);

        // "The next 1 damage that would be dealt to each creature" (Samite Censer-Bearer, Kitsune Palliator), "to target creature and each other
        // creature that shares a color with it" (Wojek Apothecary): a shield of its own for each there is now.
        if (amount is not null && (prevent.To is ObjectSelector { Quantifier: Quantifier.Each } || prevent.To is Union { Conjunction: Connective.And } every && every.Members.Any(x => x is ObjectSelector { Quantifier: Quantifier.Each })))
        {
            var members = prevent.To is Union all ? all.Members : [prevent.To];
            foreach (var one in members.SelectMany(x => Resolver.Targets(x, ctx)).Distinct().ToList())
                Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, amount, combat, [one], null, from?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), fromSelector, expires, NoncombatOnly: noncombat, ThisCombat: thisCombat)));
            return;
        }

        // "To any number of targets, divided as you choose": a shield for each.
        if (prevent.Divided)
        {
            if (amount is not { } whole || to is not { Count: > 0 } sharers)
                return;
            var shares = Divide(ctx.Controller, whole, sharers, ctx.Source);
            for (var i = 0; i < sharers.Count; i++)
                if (shares[i] is > 0 and var share)
                    Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, share, combat, [sharers[i]], null, null, null, expires, NoncombatOnly: noncombat)));
            return;
        }

        Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, amount, combat, to, toSelector, from?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), fromSelector, expires, NoncombatOnly: noncombat, Then: Held(prevent.Then, ctx, out var held), ThisCombat: thisCombat, ByTargeting: byTargeting, Holds: asLong) { Held = held }));
        if (prevent.ToAndBy)
            Emit(new ShieldCreated(new PreventionShield(State.NextShieldId, ctx.Controller, ctx.Source, amount, combat, null, null, to?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), toSelector, expires, NoncombatOnly: noncombat, ThisCombat: thisCombat)));
    }

    /// <summary>
    /// What a shield will do, with what it names fixed as the shield is made: the targets chosen for it ("if damage is
    /// prevented this way, {this} deals that much damage to any target") and what earlier words were bound to.
    /// </summary>
    static Effect Held(Effect then, EffectContext ctx, out ImmutableDictionary<string, ImmutableList<TargetRef>> held)
    {
        held = null;
        if (then is null)
            return null;
        var kept = ImmutableDictionary.CreateBuilder<string, ImmutableList<TargetRef>>();
        var fixedThen = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(then, node =>
        {
            if (node is Reference { Binding: { } said } && ctx.Bindings?.TryGetValue(said, out var known) == true)
                kept[said] = known;
            if (node is not (ObjectSelector { Quantifier: Quantifier.Target } or PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent }) || !ctx.TargetsBySelector.TryGetValue(node, out var chosen))
                return node;
            var name = $"#held{kept.Count}";
            kept[name] = chosen;
            return new Reference(name, "it");
        });
        held = kept.Count > 0 ? kept.ToImmutable() : null;
        return fixedThen;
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
        var until = Interpreter.UntilTurn(redirect.Duration, State, ctx.Controller);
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
                // "Creatures other than target creature" (Terrifying Presence): the one chosen, kept with the shield.
                if (group.Filter?.With?.Any(x => x is Related { Relation: Relation.OtherThan, To: ObjectSelector { Quantifier: Quantifier.Target } or Reference }) == true)
                    group = group with
                    {
                        Filter = group.Filter with
                        {
                            With = group.Filter.With.Select(x => x is Related { Relation: Relation.OtherThan, To: ObjectSelector { Quantifier: Quantifier.Target } or Reference } other
                                ? other with { To = new PinnedTargets(Resolver.Targets(other.To, ctx).ToImmutableList()) } : x).ToList(),
                        },
                    };
                // "Creatures target opponent controls" (Encircling Fissure): that opponent, kept with the shield.
                if (group.Filter?.Controller is { Player: PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent or PlayerKind.ThatPlayer } or Reference } theirs)
                    group = group with { Filter = group.Filter with { Controller = theirs with { Player = new PinnedTargets(Resolver.Players(theirs.Player, ctx).Select(TargetRef.Of).ToImmutableList()) } } };
                return (null, group);
            case PlayerSelector { Kind: PlayerKind.Players or PlayerKind.EachPlayer or PlayerKind.AnyPlayer } players:
                return (null, players);
            // "To you and creatures you control this turn": the creatures as they are when damage would be dealt, one that came
            // after among them (611.2c: no characteristic is changed, so the set isn't fixed).
            case Union { Members: { } both } union when both.All(x => x is PlayerSelector { Kind: PlayerKind.You or PlayerKind.AnyOpponent }
                or ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Other: false, Filter: { With: null or { Count: 0 }, Controller: null or { Player: PlayerSelector { Kind: PlayerKind.You or PlayerKind.AnyOpponent } } } }):
                return (null, union);
            case ObjectSelector { Quantifier: Quantifier.Any } any when choose:
            {
                // (The source of an ability on the stack may have left since (609.7a): Mogg Fanatic, sacrificed for it.)
                var candidates = State.All
                    .Where(x => (x.Zone is Zone.Battlefield or Zone.Stack || State.Stack.Any(item => item.Source == x.Id)) && Filters.Matches(State, any.Filter with { Zone = null }, x with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source, ctx: ctx))
                    .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                if (candidates.Count == 0)
                    return ([], null);
                // Named as a target so agents treat the choice as a hostile one: the source whose damage is being stopped or sent back.
                var picked = Decide(new ChooseTargets(ctx.Controller, "Choose a target source", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
                return ([picked], null);
            }
            default:
                return (Resolver.Targets(selector, ctx), null);
        }
    }

    /// <summary>
    /// "The damage can't be prevented" said of the damage the step before deals ("it deals an amount of damage of your choice
    /// to you and target creature. The damage can't be prevented"): the rule, its controller and source, while that damage is dealt.
    /// </summary>
    internal (DamageCantBePrevented Rule, PlayerId Controller, ObjectId? Source)? TheDamageCantBePrevented { get; set; }

    /// <summary>
    /// Whether damage from <paramref name="source"/> to <paramref name="target"/> can't be prevented: by an effect this turn
    /// ("damage can't be prevented this turn"), a permanent's rule, or because the source is a spell whose text says its
    /// damage can't be ("the damage can't be prevented"); and whether it can't be redirected either ("that damage can't be
    /// prevented or dealt instead to another permanent or player"). Damage that can't be prevented can otherwise still be
    /// dealt instead to something else: that's a replacement, not prevention.
    /// </summary>
    (bool CantPrevent, bool CantRedirect) Unpreventable(ObjectId? source, TargetRef target, bool combat)
    {
        var cantPrevent = false;
        var cantRedirect = false;
        // "Damage that would be dealt to that creature this turn …", "if this spell would deal damage to a creature, that damage …": only that recipient's.
        void Holds(DamageCantBePrevented rule, PlayerId you, ObjectId? holder)
        {
            if (rule.To is not null && !Reaches(rule.To, target, you, holder))
                return;
            cantPrevent = true;
            cantRedirect |= rule.NoRedirect;
        }

        static bool SaysSo(DamageCantBePrevented rule) => rule is { Source: null, Duration: null, Which: null or "The" };
        var dealer = source is { } id ? State.Object(id) : null;
        if (dealer is not null)
            foreach (var ability in dealer.Card.Abilities)
                if ((CardDefinition.Unwrap(ability) switch { SpellAbility { Effect: DamageCantBePrevented rule } => rule, EffectLine { Effect: DamageCantBePrevented rule } => rule, _ => null }) is { } spelled && SaysSo(spelled))
                    Holds(spelled, dealer.Controller, dealer.Id);
        if (dealer is { Zone: Zone.Stack } && OwnRuleUnderCondition(dealer, x => x is DamageCantBePrevented rule && SaysSo(rule)))
            cantPrevent = true;
        if (TheDamageCantBePrevented is { } said && said.Source == source)
            Holds(said.Rule, said.Controller, said.Source);
        foreach (var (effect, _, holder) in Characteristics.StaticEffects(State))
            if (effect is DamageCantBePrevented { Duration: null } standing && (standing.Which != "Combat" || combat))
                switch (standing.Source)
                {
                    case null:
                    case Self when source == holder.Id:
                    case ObjectSelector objects when dealer is not null && Filters.Matches(State, objects.Filter ?? new ObjectFilter(), dealer, holder.Controller, holder.Id, objects.Other ? holder.Id : null):
                        Holds(standing, holder.Controller, holder.Id);
                        break;
                }
        foreach (var entry in State.UnpreventableList)
        {
            if (entry.CombatOnly && !combat || State.Turn < entry.FromTurn)
                continue;
            switch (entry.Source)
            {
                case null:
                case Self when entry.Holder is { } holder && source == holder:
                case ObjectSelector objects when dealer is not null && Filters.Matches(State, objects.Filter ?? new ObjectFilter(), dealer, entry.Controller, entry.Holder, objects.Other ? entry.Holder : null):
                    if (entry.To is not null ? entry.To.Contains(target) : entry.ToSelector is null || Reaches(entry.ToSelector, target, entry.Controller, entry.Holder))
                    {
                        cantPrevent = true;
                        cantRedirect |= entry.NoRedirect;
                    }
                    break;
            }
        }
        return (cantPrevent, cantRedirect);
    }

    /// <summary>Whether a recipient selector read as damage is dealt ("a creature", "you") means <paramref name="target"/>, from its holder's view.</summary>
    bool Reaches(Selector selector, TargetRef target, PlayerId you, ObjectId? holder) =>
        selector switch
        {
            ObjectSelector objects => target.IsObject && State.Object(target.Object.Value) is { } obj && Filters.Matches(State, (objects.Filter ?? new ObjectFilter()) with { Zone = null }, obj, you, holder, objects.Other ? holder : null),
            PlayerSelector players => target.IsPlayer && Resolver.Players(State, players, you, holder).Contains(target.Player.Value),
            Union union => union.Members.Any(x => Reaches(x, target, you, holder)),
            _ => false,
        };

    /// <summary>Marks the prevention a shield counter makes: "if damage would be dealt to a permanent with a shield counter on it, prevent that damage and remove a shield counter from it".</summary>
    static readonly Effect ShieldCounterRule = new RemoveCounters(new Self(), new CounterSpec(ShieldCounter, new Fixed(1)));

    /// <summary>Protection from the source, a permanent's or a player's ("you have protection from each of your opponents"), as the prevention it makes.</summary>
    IEnumerable<PreventionShield> ProtectionShields(ObjectId? source, TargetRef target)
    {
        if (source is not { } from || State.Object(from) is not { } dealer)
            yield break;
        if (target.IsObject && State.Object(target.Object.Value) is { } victim && Keywords.ProtectedFrom(State, victim, Characteristics.Of(State, victim), dealer, asDamage: true))
            yield return new PreventionShield(0, victim.Controller, victim.Id, null, false, [target], null, null, null, null);
        if (target.IsPlayer && PlayerProtectedFrom(State, target.Player.Value, dealer, asDamage: true))
            yield return new PreventionShield(0, target.Player.Value, null, null, false, [target], null, null, null, null);
    }

    /// <summary>
    /// A shield counter on the permanent the damage would be dealt to, as the prevention it makes. One that has prevented
    /// damage in the event open now goes on preventing that event's damage, though it's removed as the event ends.
    /// </summary>
    IEnumerable<PreventionShield> ShieldCounterShields(TargetRef target)
    {
        if (!target.IsObject || State.Object(target.Object.Value) is not { Zone: Zone.Battlefield } victim)
            yield break;
        var shield = new PreventionShield(0, victim.Controller, victim.Id, null, false, [target], null, null, null, null, Then: ShieldCounterRule, Origin: ShieldCounterRule);
        if (victim.CountersOf(ShieldCounter) > 0 || _appliedThisDamageEvent.ContainsKey(KeyOf(shield, target)))
            yield return shield;
    }

    /// <summary>Whether applying a shield first or last can make no difference: it prevents all of what it meets, is never used up, and does nothing else.</summary>
    static bool Plain(PreventionShield shield) =>
        shield is { Remaining: null, OneShot: false, Then: null, AllBut: 0, Half: null, Optional: false, Threshold: null, Modifier: null } && !shield.Redirects;

    /// <summary>How a shield or modifier reads when the affected player chooses which applies first.</summary>
    string Describe(PreventionShield shield, DamageModifierStep modifier)
    {
        var from = (shield?.Source ?? modifier?.Ctx.Source) is { } id && (State.Object(id) ?? State.LastKnownOf(id)) is { } named ? named.Card.Name : "an effect";
        if (modifier is not null)
            return $"{from}: change the amount of damage";
        var what = shield.Redirects ? "deal the damage to something else instead"
            : shield.Half is { } part ? part.StartsWith(ByLot, StringComparison.Ordinal) ? "prevent some of the damage at random" : "prevent half of the damage"
            : shield.AllBut > 0 ? $"prevent all but {shield.AllBut} of the damage"
            : shield.Remaining is { } left ? $"prevent {left} of the damage" : "prevent the damage";
        return shield.Then is { } then ? $"{from}: {what}, then {Interpreter.Describe(then)}" : $"{from}: {what}";
    }

    /// <summary>
    /// The damage left after the replacement and prevention effects that apply to it, the affected player or the affected
    /// permanent's controller choosing which applies next where more than one would (rule 616.1). Each applies once, and
    /// after each the rest are checked again: "if a source would deal 3 or less damage" may no longer apply after a doubling.
    /// Where none of the order can matter (all of them prevent all of it and do nothing else), the first one does.
    /// </summary>
    int Prevent(ObjectId? source, TargetRef target, int amount, bool combat)
    {
        var (cantPrevent, cantRedirect) = Unpreventable(source, target, combat);
        var modifiers = Modifiers(source, target, combat);
        // The modifiers first, then shields set up by effects (they can be used up), then those permanents state: the
        // order taken when there's no choice to make.
        var shields = ProtectionShields(source, target).ToList();
        shields.AddRange(State.ShieldList.Where(x => x.Modifier is null));
        // "For each 1 damage that would be dealt to this creature, if it has a +1/+1 counter on it, …": what a permanent's
        // shield prevents in one event is shared among the event's damage.
        shields.AddRange(StaticShields().Concat(ReplacementShields())
            .Select(x => x.Remaining is { } stated && _appliedThisDamageEvent.TryGetValue(KeyOf(x, target), out var before) ? x with { Remaining = Math.Max(0, stated - before.Prevented) } : x)
            .Select(x => source is { } dealing && SharedAmongRecipients(x) && _sharedThisDamageEvent.TryGetValue((x.Source, x.Origin, dealing), out var already) ? x with { Remaining = Math.Max(0, x.Remaining.Value - already) } : x));
        shields.AddRange(ShieldCounterShields(target));
        PlayerId? chooser = target.IsPlayer ? target.Player.Value : State.Object(target.Object.Value)?.Controller;
        var redirected = new List<(TargetRef To, int Amount, int Shield)>();
        while (amount > 0)
        {
            var usable = new List<(DamageModifierStep Modifier, PreventionShield Shield, TargetRef? Instead)>();
            foreach (var modifier in modifiers)
                if (MeetsThreshold(modifier.Threshold, amount, modifier.Ctx))
                    usable.Add((modifier, null, null));
            foreach (var candidate in shields)
                if (Usable(candidate, out var elsewhere))
                    usable.Add((null, candidate, elsewhere));
            if (usable.Count == 0)
                break;
            var pick = usable.Count == 1 || chooser is null || usable.All(x => x.Shield is { } plain && Plain(plain)) ? usable[0]
                : usable[Math.Clamp(Decide(new ChooseOne(chooser.Value, DamageOrderPrompt, usable.Select(x => Describe(x.Shield, x.Modifier)).ToImmutableList())).Index, 0, usable.Count - 1)];
            if (pick.Modifier is { } chosen)
            {
                modifiers.Remove(chosen);
                amount = ApplyStep(chosen, amount);
                continue;
            }
            var shield = pick.Shield;
            shields.RemoveAt(shields.FindIndex(x => ReferenceEquals(x, shield)));
            var instead = pick.Instead;
            // "Prevent half that damage, rounded up"; "prevent all but 1 of that damage".
            var prevented = shield.Half is { } half ? PreventedPart(half, amount, asked: false)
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
            // (Damage that can't be prevented is dealt all the same: only what else the prevention does is done.)
            if (!shield.KeepDamage && (shield.Redirects || !cantPrevent))
            {
                amount -= prevented;
                if (instead is { } redirectTo)
                    redirected.Add((redirectTo, prevented, shield.Id));
                else
                    Emit(new DamagePrevented(source, target, prevented));
            }
            UseShield(shield, prevented);
            if (_damageEventDepth > 0 && source is { } dealt && SharedAmongRecipients(shield))
                _sharedThisDamageEvent[(shield.Source, shield.Origin, dealt)] = _sharedThisDamageEvent.GetValueOrDefault((shield.Source, shield.Origin, dealt)) + prevented;
            Prevented(shield, target, prevented, source);
        }

        foreach (var (to, dealt, shieldId) in redirected)
        {
            _redirecting.Add(shieldId);
            try { DealDamage(source, to, dealt, combat); }
            finally { _redirecting.Remove(shieldId); }
        }
        return amount;

        bool Usable(PreventionShield shield, out TargetRef? instead)
        {
            instead = null;
            if (!Applies(shield, source, target, combat))
                return false;
            if (shield.Redirects)
            {
                instead = shield.RedirectedTo(State, source);
                // Damage isn't redirected where it can't be, to what it would already be dealt to, to a permanent that's gone, or by a shield that already redirected it.
                if (cantRedirect || instead is not { } to || _redirecting.Contains(shield.Id) || to == target || to.IsObject && State.Object(to.Object.Value) is not { Zone: Zone.Battlefield })
                    return false;
            }
            else if (cantPrevent && !shield.KeepDamage && !StillDoes(shield))
                return false;
            // "If a source would deal 3 or less damage to this creature": only damage of that size.
            if (shield.Threshold is not null && !MeetsThreshold(shield.Threshold, amount))
                return false;
            var prevents = shield.Half is { } half ? PreventedPart(half, amount, asked: true)
                : shield.AllBut > 0 ? Math.Max(0, amount - shield.AllBut) : shield.Remaining is { } remaining ? Math.Min(remaining, amount) : amount;
            return prevents > 0 || shield.OneShot && shield.Half is not null;
        }
    }

    /// <summary>
    /// Whether a prevention that prevents nothing, the damage being such as can't be, does the rest of what it says (615.12): "remove that many
    /// +1/+1 counters from it", a shield counter's removal; not what goes by the damage "prevented this way", nor a "next time" shield's.
    /// </summary>
    static bool StillDoes(PreventionShield shield) =>
        shield is { Then: { } then, OneShot: false, Optional: false }
        && !MTGRulesIR.Lowering.NodeWalker.Nodes(then).Any(x => x is AmountThisWay { Kind: "DamagePrevented" } or DamageOrLifeTotal { Change: "Prevented" } or Conditional);

    /// <summary>What a replacement does besides preventing: "prevent that damage. remove a +1/+1 counter from this creature".</summary>
    void AfterPreventing(PreventionShield shield, TargetRef target, int prevented, ObjectId? dealer = null)
    {
        if (shield.Then is not { } then)
            return;
        var about = shield.KeepDamage && dealer is { } src ? TargetRef.Of(src) : target;
        var ctx = new EffectContext(this, shield.Controller, shield.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Last: [about], LastAmount: prevented,
            // "Put that many +1/+1 counters on {this} and that player mills that many cards" (Szadek): the player, whatever else was done to since.
            TriggerSubject: about.IsPlayer ? about : null);
        var named = shield.Held?.ToDictionary(x => x.Key, x => x.Value) ?? [];
        if (dealer is { } dealt && AboutTheDealer(shield))
            named[DealerBinding] = [TargetRef.Of(dealt)];
        if (named.Count > 0)
            ctx = ctx with { Bindings = named };
        // The amount as it is now, for what is only done later ("at the beginning of the next end step, … for each 1 damage prevented this way").
        then = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(then, node =>
            node is AmountThisWay { Kind: "DamagePrevented" } or DamageOrLifeTotal { Unit: "Damage", Change: "Prevented", When: "ThisWay" } ? new Fixed(prevented) : node);
        // "Remove that many +1/+1 counters from Sekki, and create that many …": as much as the damage, however many counters there were.
        if (then is Sequence)
            then = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(then, node => node is CreateTokens { Count: Special { Kind: "ThatMuch" } } made ? made with { Count = new Fixed(prevented) } : node);
        // "When damage is prevented this way, this creature deals that much damage to any other target" (Phyrexian Vindicator): a trigger of its own, which chooses its target.
        if ((then as DealDamage ?? (then is Sequence { Steps: [DealDamage alone] } ? alone : null)) is { } only
            && MTGRulesIR.Lowering.NodeWalker.Nodes(only).Any(x => x is ObjectSelector { Quantifier: Quantifier.Target }))
        {
            LastOptionalTaken = true;
            then = new WhenDone(null, (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(only, node => node is Special { Kind: "ThatMuch" or "ThatMany" } ? new Fixed(prevented) : node));
        }
        // "When one or more counters are removed from this creature this way, it deals that much damage to any target" (Magma Pummeler): as much as
        // was prevented, however many counters there were, as its ruling has it.
        if (then is Sequence { Steps: [_, .., WhenDone whenDone] steps })
            Interpreter.Execute(whenDone, Interpreter.Execute(new Sequence([.. steps.Take(steps.Count - 1)]), ctx) with { LastAmount = prevented });
        else
            Interpreter.Execute(then, ctx);
    }

    /// <summary>What a creature that has lost its own "prevent all damage that would be dealt to this creature" is marked with (LoseAbility).</summary>
    internal const string LostPrevention = "LostPrevention";

    /// <summary>Prevention stated by static abilities on the battlefield ("prevent all damage that would be dealt to this creature by artifact creatures").</summary>
    IEnumerable<PreventionShield> StaticShields()
    {
        foreach (var (effect, objects, source) in Characteristics.StaticEffects(State))
            // "Equipped creature has 'prevent all damage that would be dealt to this creature'" (Caduceus, Staff of Hermes): each that is given it.
            if (effect is GrantAbility { Ability: EffectLine { Effect: PreventDamage { Duration: null, To: Self, Source: null, ToAndBy: false, Amount: Special { Kind: "All" } } given } })
            {
                foreach (var holder in State.Battlefield.Where(x => Characteristics.Applies(State, objects, source, x)))
                    yield return new PreventionShield(0, holder.Controller, holder.Id, null, given.Kind == "Combat", [TargetRef.Of(holder.Id)], null, null, null, null);
            }
            else if (effect is PreventDamage { Duration: null } prevent && prevent.Amount is Special { Kind: "All" } or Fixed)
            {
                // "Until end of turn, this creature loses 'prevent all damage that would be dealt to this creature'" (Glittering Lion).
                if (prevent.To is Self && State.Temporary.Any(x => x.Target == source.Id && x.Restrictions?.Contains(LostPrevention) == true && x.ActiveIn(State)))
                    continue;
                var amount = prevent.Amount is Fixed fixedAmount ? fixedAmount.Value : (int?)null;
                ImmutableList<TargetRef> FixedOf(Selector selector) =>
                    selector switch
                    {
                        Self => [TargetRef.Of(source.Id)],
                        ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedTo is { } host => [TargetRef.Of(host)],
                        // (Attached to nothing: no creature, rather than any.)
                        ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedToPlayer is null => [],
                        PlayerSelector { Kind: PlayerKind.You } => [TargetRef.Of(source.Controller)],
                        _ => null,
                    };
                Selector Later(Selector selector) => FixedOf(selector) is null ? selector : null;
                var to = FixedOf(prevent.To);
                var shield = new PreventionShield(0, source.Controller, source.Id, amount, prevent.Kind == "Combat", to, Later(prevent.To), FixedOf(prevent.Source)?.Select(x => x.Object ?? default).ToImmutableList(), Later(prevent.Source), null, NoncombatOnly: prevent.Kind == "Noncombat", Origin: prevent);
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
                        // (Attached to nothing: no creature, rather than any.)
                        ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedToPlayer is null => [],
                        PlayerSelector { Kind: PlayerKind.You } => [TargetRef.Of(source.Controller)],
                        // "… dealt to enchanted creature is dealt to its controller instead": whoever controls what it's on.
                        PlayerSelector { Kind: PlayerKind.ControllerOf } when source.AttachedTo is { } held && State.Object(held) is { } holder => [TargetRef.Of(holder.Controller)],
                        _ => null,
                    };
                if (FixedOf(redirect.To) is not { Count: > 0 } destination)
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
        // Only damage a resolving spell or ability that targets the recipient causes.
        if (shield.ByTargeting && !(State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { } causing && causing.Targets.Contains(target)))
            return false;
        if (shield.ToSelector is { } toSelector && !Means(toSelector, target, shield))
            return false;
        if (shield.From is { } from && (source is not { } dealer || !from.Contains(dealer)))
            return false;
        // "If they share a color": the source read with the recipient named as the "would" names it.
        if (shield.FromSelector is { } fromSelector && (source is not { } by || !Means(fromSelector, TargetRef.Of(by), shield, Naming(shield, target))))
            return false;
        // "While it has a +1/+1 counter on it": read as the damage would be dealt, once for the event (a shield that has
        // applied to this recipient in the event open now goes on applying to it).
        if (shield.Holds is { } holds && !_appliedThisDamageEvent.ContainsKey(KeyOf(shield, target))
            && Conditions.Evaluate(holds, EffectContext.Snapshot(State, shield.Controller, shield.Source)) != true)
            return false;
        return true;
    }

    /// <summary>Damage from several sources dealt at once (a combat damage step): one damage event, a shield that meets several sources' damage using up the damage its player chooses (615.7).</summary>
    public void DealDamageAtOnce(List<(ObjectId Source, TargetRef Target, int Amount)> damage, bool combat)
    {
        using var damageEvent = DamageEvent();
        foreach (var (source, target, amount) in ShieldChosenOrder(damage, combat))
            DealDamage(source, target, amount, combat);
    }

    /// <summary>The question for the affected player when a "prevent the next N damage" shield meets several sources' damage at once (rule 615.7).</summary>
    public const string ShieldDamageOrderPrompt = "Which damage does the shield prevent first?";

    /// <summary>
    /// Rule 615.7: when a shield that prevents the next N damage to something meets damage from several sources dealt at
    /// once (combat damage from two blockers), the affected player chooses which of that damage it prevents. The damage is
    /// put in the order they choose, source by source, for as long as the shield has some left to prevent; it is then used
    /// up in that order (Prevent). Any other damage keeps its place.
    /// </summary>
    List<(ObjectId Source, TargetRef Target, int Amount)> ShieldChosenOrder(List<(ObjectId Source, TargetRef Target, int Amount)> damage, bool combat)
    {
        var rank = new Dictionary<(ObjectId, TargetRef), int>();
        foreach (var target in damage.Select(x => x.Target).Distinct().ToList())
        {
            var dealt = damage.Where(x => x.Target == target && x.Amount > 0).GroupBy(x => x.Source).Select(g => (Source: g.Key, Amount: g.Sum(x => x.Amount))).ToList();
            if (dealt.Count < 2)
                continue;
            PlayerId? chooser = target.IsPlayer ? target.Player.Value : State.Object(target.Object.Value)?.Controller;
            if (chooser is null)
                continue;
            foreach (var shield in State.ShieldList.Where(x => x is { Id: > 0, Remaining: > 0, Modifier: null, OneShot: false, Half: null, AllBut: 0, Threshold: null }))
            {
                var met = dealt.Where(x => !rank.ContainsKey((x.Source, target)) && Applies(shield, x.Source, target, combat)).ToList();
                var left = shield.Remaining.Value;
                while (met.Count > 1 && left > 0)
                {
                    var options = met.Select(x => $"{(State.Object(x.Source)?.Card.Name ?? "a source")}: {x.Amount} damage").ToImmutableList();
                    var pick = met[Math.Clamp(Decide(new ChooseOne(chooser.Value, ShieldDamageOrderPrompt, options)).Index, 0, met.Count - 1)];
                    rank[(pick.Source, target)] = rank.Count;
                    met.Remove(pick);
                    left -= pick.Amount;
                }
            }
        }
        if (rank.Count == 0)
            return damage;
        return damage.Select((x, i) => (x, i)).OrderBy(p => rank.TryGetValue((p.x.Source, p.x.Target), out var r) ? r : int.MaxValue).ThenBy(p => p.i).Select(p => p.x).ToList();
    }

    /// <summary>A context in which the binding a shield's recipient selector carries ("a creature" as #1) names <paramref name="target"/>, for a source selector that refers to it.</summary>
    EffectContext Naming(PreventionShield shield, TargetRef target) =>
        shield.ToSelector is ObjectSelector { Binding: { } binding }
            ? EffectContext.Snapshot(State, shield.Controller, shield.Source) with { Bindings = new Dictionary<string, ImmutableList<TargetRef>> { [binding] = [target] } }
            : null;

    /// <summary>Whether a selector kept for later means <paramref name="target"/> now, read from the shield's controller and source.</summary>
    bool Means(Selector selector, TargetRef target, PreventionShield shield, EffectContext naming = null)
    {
        switch (selector)
        {
            case PlayerSelector players:
                return target.IsPlayer && (players.Kind is PlayerKind.Players or PlayerKind.EachPlayer or PlayerKind.AnyPlayer || Resolver.Players(State, players, shield.Controller, shield.Source).Contains(target.Player.Value));
            // "To a permanent or player": the player among them, an opponent where it says so.
            case ObjectSelector players when target.IsPlayer:
                return players.Filter?.Kinds?.Any(x => x.Value == nameof(ObjectKind.Player)) == true
                    && !(players.Filter.Qualifiers?.Any(x => x.Quality == "Opponent") == true && target.Player == shield.Controller)
                    && (players.Filter.Controller is not { } whose || Resolver.Players(State, whose.Player, shield.Controller, shield.Source).Contains(target.Player.Value) != whose.Negated);
            case ObjectSelector objects when target.IsObject && InDamage(target.Object.Value) is { } obj:
                // (The players named beside them are no kind of object.)
                if (objects.Filter?.Kinds is { Count: > 0 } kinds && kinds.Any(x => x.Value == nameof(ObjectKind.Player)))
                {
                    if (kinds.All(x => x.Value == nameof(ObjectKind.Player)))
                        return false;
                    objects = objects with { Filter = objects.Filter with { Kinds = kinds.Where(x => x.Value != nameof(ObjectKind.Player)).ToList() } };
                }
                return Filters.Matches(State, objects.Filter, obj, shield.Controller, shield.Source, objects.Other ? shield.Source : null, ctx: naming);
            case Union union:
                return union.Members.Any(x => Means(x, target, shield, naming));
            default:
                return false;
        }
    }
}
