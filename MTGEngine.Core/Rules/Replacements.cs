namespace MTGEngine.Core;

/// <summary>
/// A replacement set up by an effect for named objects: "if that creature would die this turn, exile it instead",
/// "if that spell is countered this way, exile it instead". Each object is held with its zone-change count, so the
/// replacement follows the object and not a new one the card becomes after it moves.
/// </summary>
/// <param name="Owner">Whose cards it applies to, for "would be put into your graveyard"; null for anyone's.</param>
/// <param name="Position">Where in a library: "put it on the bottom of its owner's library instead"; -1 for anywhere else.</param>
/// <remarks><see cref="Then"/>: what the replacement adds once the object is moved ("if you do, it becomes plotted"), run for <see cref="Holder"/>.</remarks>
public sealed record ZoneReplacement(string Event, ImmutableList<(ObjectId Object, int ZoneChangeCount)> Objects, Zone To, int? ExpiresAfterTurn, ObjectFilter Any = null, PlayerId? Controller = null, PlayerId? Owner = null, int Position = -1, Effect Then = null, ObjectId? Holder = null);

/// <summary>"The next time you would draw a card this turn, … instead": what replaces the player's next draw, run as the source's controller's effect.</summary>
public sealed record DrawReplacement(PlayerId Player, Effect Instead, ObjectId? Source, PlayerId Controller, int? ExpiresAfterTurn, bool Repeats = false)
{
    /// <summary>What was chosen as it was set up, by the names <see cref="Instead"/> has for it.</summary>
    public ImmutableDictionary<string, ImmutableList<TargetRef>> Held { get; init; }
}

public sealed partial class Game
{
    /// <summary>Whether a replacement stands in for drawing a card.</summary>
    /// <summary>"If an opponent would draw two or more cards": a replacement of a draw of several as one, not of each card's.</summary>
    static bool IsWholeDraw(Replacement replacement) => replacement.Would is WouldHappen { What: MTGRulesIR.Model.Draw { Count: Special { Kind: "TwoOrMore" } } };

    public static bool IsDrawReplacement(Replacement replacement) => replacement.Would is WouldHappen { What: MTGRulesIR.Model.Draw };

    /// <summary>
    /// The draw replacements applied to the draw under way, and so to the draws standing in for it: each gets one chance
    /// at an event and what replaces it (614.5). Keyed by the one-shot record, or the holder and the replacement it states.
    /// </summary>
    readonly List<object> _drawReplacing = [];

    /// <summary>Whether what is carried out now stands in for a draw.</summary>
    internal bool ReplacingADraw => _drawReplacing.Count > 0;

    /// <summary>True while the active player draws their draw step's card.</summary>
    bool _drawStepDraw;

    /// <summary>A draw replacement that could apply to a draw: what it does instead, whose effect it is, and what to key it by.</summary>
    sealed record DrawReplacementOption(object Key, Effect Instead, ObjectId? Source, PlayerId Controller, DrawReplacement OneShot, string Name);

    /// <summary>
    /// "If you would draw a card, … instead": the one-shot replacements waiting for this player's next draw and the standing
    /// ones on permanents that cover it, less those already applied to this draw. With more than one, the player who would
    /// draw chooses which applies (616.1). True when the draw was replaced; an optional replacement declined ("you may
    /// instead") leaves the draw to the others, and to happen if none applies.
    /// </summary>
    bool ReplaceDraw(PlayerId player)
    {
        List<object> declined = [];
        while (true)
        {
            var options = DrawReplacementOptions(player).Where(x => !_drawReplacing.Contains(x.Key) && !declined.Contains(x.Key)).ToList();
            if (options.Count == 0)
                return false;
            var chosen = options.Count == 1 ? options[0]
                : options[Math.Clamp(Decide(new ChooseOne(player, "Choose the replacement to apply to your draw", options.Select(x => x.Name).ToImmutableList())).Index, 0, options.Count - 1)];
            _drawReplacing.Add(chosen.Key);
            // A draw the replacement makes isn't the draw step's own ("except the first one they draw in each of their draw steps").
            var drawStep = _drawStepDraw;
            _drawStepDraw = false;
            try
            {
                // "That player", "they": the player who would have drawn. Where a cycling ability caused the draw, "#cycled" is the cycled card.
                var bindings = new Dictionary<string, ImmutableList<TargetRef>>();
                if (State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { Costs: { } resolvingCosts, Source: { } cycledCard }
                    && resolvingCosts.Any(c => c is DiscardThis { Cycling: true }))
                    bindings["#cycled"] = [TargetRef.Of(cycledCard)];
                foreach (var (name, chosenThen) in chosen.OneShot?.Held ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty)
                    bindings[name] = chosenThen;
                var ctx = new EffectContext(this, chosen.Controller, chosen.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), 0, bindings,
                    Last: chosen.Controller == player ? null : [TargetRef.Of(player)], TriggerSubject: TargetRef.Of(player));
                var before = Log.Count;
                Interpreter.Execute(chosen.Instead, ctx);
                // "You may instead …": applied once its controller says so, even if it then finds nothing to do (an empty library).
                if (chosen.Instead is Optional && !(Log.Skip(before).OfType<ChoiceMade>().FirstOrDefault(x => x.Prompt == "may") is { } may ? may.Choice == "yes" : LastOptionalTaken))
                {
                    declined.Add(chosen.Key);
                    continue;
                }
                // "The next time you would draw a card" is used up; "until end of turn, if target player would draw a card" isn't.
                if (chosen.OneShot is { Repeats: false } used)
                    Emit(new DrawReplacementUsed(used));
                return true;
            }
            finally
            {
                _drawReplacing.Remove(chosen.Key);
                _drawStepDraw = drawStep;
            }
        }
    }

    /// <summary>
    /// The draw replacements that cover this player's draw now: one-shots waiting for it first, then each permanent's
    /// standing "if [a player] would draw a card, … instead" naming the player whose circumstance holds ("except the first
    /// one they draw in each of their draw steps", "while you have no cards in hand"). "Draw that many cards plus one
    /// instead" is the whole draw's (Draw), not a card's.
    /// </summary>
    IEnumerable<DrawReplacementOption> DrawReplacementOptions(PlayerId player)
    {
        foreach (var oneShot in State.DrawReplacementList.Where(x => x.Player == player))
            yield return new DrawReplacementOption(oneShot, oneShot.Instead, oneShot.Source, oneShot.Controller, oneShot, (oneShot.Source is { } named ? State.Object(named)?.Card.Name : null) ?? "a draw replacement");
        foreach (var (holder, replacement) in StandingDrawReplacements(player))
            if (!DrawsOneMore(replacement.Instead) && !IsWholeDraw(replacement))
                yield return new DrawReplacementOption((holder.Id, replacement), replacement.Instead, holder.Id, holder.Controller, null, holder.Card.Name);
    }

    /// <summary>
    /// Each permanent's standing "if [a player] would draw a card, … instead" that covers this player's draw now: the
    /// player is one it names, and its circumstance holds.
    /// </summary>
    IEnumerable<(GameObject Holder, Replacement Effect)> StandingDrawReplacements(PlayerId player)
    {
        foreach (var holder in State.Battlefield.ToList())
        {
            // A face-down permanent, or one that lost its abilities, states none.
            if (holder.FaceDown || State.Temporary.Any(x => x.Target == holder.Id && x.LosesAbilities))
                continue;
            // The replacement as a line of its own, or as a static under a condition ("as long as you have one or fewer cards in hand, if you would draw …").
            foreach (var (effect, condition) in PrintedAbilities(holder).Where(x => Levels.HasAtLevel(x, State, holder)).Select(a => a switch { ReplacementAbility replaces => (replaces.Effect, (Condition)null), StaticAbility { Effect: Replacement } statics => (statics.Effect, statics.While), _ => (null, null) }))
            {
                if (effect is not Replacement { Would: WouldHappen { What: MTGRulesIR.Model.Draw } would } replacement)
                    continue;
                if (!Resolver.Players(State, would.Subject ?? new PlayerSelector(PlayerKind.You), holder.Controller, holder.Id).Contains(player))
                    continue;
                if (condition is not null && Conditions.Evaluate(condition, EffectContext.Snapshot(State, holder.Controller, holder.Id)) != true)
                    continue;
                var holds = would.While switch
                {
                    null => true,
                    DrawCircumstance { Kind: "ExceptFirstDraw" } => !_drawStepDraw,
                    // "The first time you would draw a card each turn except the first card you draw during each of your draw steps."
                    DrawCircumstance { Kind: "FirstEachTurnExceptFirstDraw" } => !_drawStepDraw && !State.ThisTurnEventList.OfType<Drew>().Any(x => x.Player == player && !x.DrawStep),
                    // "If a cycling ability of another nonland card would cause you to draw a card" (Unpredictable Cyclone).
                    DrawCircumstance { Kind: "CyclingAnotherNonland" } => State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { Costs: { } c, Source: { } cycled }
                        && c.Any(x => x is DiscardThis { Cycling: true }) && cycled != holder.Id && State.Object(cycled) is { Card.IsLand: false },
                    var circumstance => Conditions.Evaluate(circumstance, EffectContext.Snapshot(State, holder.Controller, holder.Id)) == true,
                };
                if (holds)
                    yield return (holder, replacement);
            }
        }
    }

    /// <summary>A place in a library: "just beneath the top x cards of that library", x being the effect's (a "where x is …").</summary>
    public const string BeneathTheTopX = "BeneathTheTopX";

    /// <summary>The events a zone replacement can stand in for, as the IR names them.</summary>
    /// <summary>The event of "would enter and it wasn't cast": a move to the battlefield from anywhere but the stack.</summary>
    public const string EntersUncast = "EntersUncast";

    /// <summary>"If one or more creatures would enter from exile or after being cast from exile" (Don't Blink): the event a zone replacement names.</summary>
    public const string EntersFromExile = "EntersFromExile";

    /// <summary>"Exile that spell instead of putting it into your graveyard as it resolves": a spell's own trip, not a countered one's.</summary>
    public const string ResolvesIntoGraveyard = "ResolvesIntoGraveyard";

    public static readonly ImmutableHashSet<string> ZoneEvents = ["Die", "Dies", "IsPutIntoAGraveyard", "IsPutIntoAGraveyardFromAnywhere", "IsPutIntoAGraveyardFromTheBattlefield", "LeaveTheBattlefield", "LeavesTheBattlefield", "Countered", ResolvesIntoGraveyard];

    /// <summary>Sets up a replacement an effect describes: a prevention shield for damage, a zone replacement for dying or leaving. False when it's neither.</summary>
    public bool CreateReplacement(Replacement replacement, EffectContext ctx)
    {
        var until = Interpreter.UntilTurn(replacement.Duration, State, ctx.Controller);
        var expires = until is null or -1 ? (int?)null : until;

        if (ReturnsNextSpell(replacement, out var returned))
        {
            Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, NextSpellReturns, returned, ctx.Source, ctx.Controller, State.Turn)));
            return true;
        }

        // "{x}, {t}: if a source you control would deal noncombat damage this turn, it deals that much damage plus x instead": the x paid.
        replacement = ModifierWithX(replacement, ctx.X);

        // "The next time you would draw a card this turn, … instead": waits for the player's next draw (Game.ReplaceDraw).
        if (IsDrawReplacement(replacement) && replacement.Would is WouldHappen { Subject: var drawer })
        {
            // "{x}, {t}: … instead look at the top x cards of your library" (Aladdin's Lamp): the x paid.
            if (ctx.X > 0 && !MTGRulesIR.Lowering.NodeWalker.Nodes(replacement.Instead).Any(n => n is LetVariable))
                replacement = replacement with { Instead = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(replacement.Instead, n => n is Variable { Name: "X" or "x" } ? new Fixed(ctx.X) : n) };
            var players = Resolver.Players(drawer ?? new PlayerSelector(PlayerKind.You), ctx);
            // "This enchantment deals 2 damage to any target instead" (Words of War): the target chosen now.
            var instead = Held(replacement.Instead, ctx, out var held);
            foreach (var player in players.Count > 0 ? players : [ctx.Controller])
                Emit(new DrawReplacementCreated(new DrawReplacement(player, instead, ctx.Source, ctx.Controller, expires, Repeats: !replacement.NextTime) { Held = held }));
            return true;
        }

        if (DamageReplacement(replacement) is { } damage)
        {
            var (to, toSelector) = Fix(AnyThatFits(Named(damage.To, replacement)), ctx, choose: false);
            var (from, fromSelector) = Fix(AnyThatFits(damage.From), ctx, choose: true);
            // Where redirected damage goes: a recipient fixed now ("to you", "to any target", "to this creature"), or the
            // source or its controller, read when the damage happens.
            ImmutableList<TargetRef> redirectTo = null;
            string rule = null;
            switch (damage.RedirectTo)
            {
                case null:
                    break;
                case Self:
                    redirectTo = ctx.Source is { } own ? [TargetRef.Of(own)] : [];
                    break;
                case Reference:
                    rule = "Source";
                    break;
                case PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Reference }:
                    rule = "SourceController";
                    break;
                default:
                    redirectTo = Fix(damage.RedirectTo, ctx, choose: true).Fixed ?? [];
                    break;
            }
            if (damage.RedirectTo is not null && rule is null && redirectTo.Count == 0)
                return true;
            Emit(new ShieldCreated(new PreventionShield(0, ctx.Controller, ctx.Source, damage.Amount, damage.CombatOnly, to, toSelector,
                from?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), fromSelector, expires ?? State.Turn, replacement.NextTime, Held(damage.Then, ctx, out var held),
                redirectTo, damage.AllBut, rule, damage.Optional, Half: damage.Half,
                // "The next time target creature would deal combat damage to one or more players this combat": gone as the combat ends.
                ThisCombat: replacement.Duration is ThisTurn { Period: "Combat" }, KeepDamage: damage.KeepDamage,
                NoncombatOnly: replacement.Would is WouldHappen { What: MTGRulesIR.Model.DealDamage { Kind: "Noncombat" } }) { Held = held }));
            return true;
        }

        // "Each time target permanent would deal damage this turn, it deals double that damage instead": a modifier that lasts a while.
        if (DamageModifier(replacement) is { } modifier)
        {
            var (to, toSelector) = Fix(AnyThatFits(Named(modifier.To, replacement)), ctx, choose: false);
            var (from, fromSelector) = Fix(AnyThatFits(modifier.From), ctx, choose: true);
            Emit(new ShieldCreated(new PreventionShield(0, ctx.Controller, ctx.Source, null, modifier.Kind == "Combat", to, toSelector,
                from?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), fromSelector, expires ?? State.Turn, replacement.NextTime,
                // "If a source you control would deal noncombat damage …", "if any source would deal 1 or more damage …".
                Threshold: modifier.Threshold, NoncombatOnly: modifier.Kind == "Noncombat", Modifier: modifier.Amount)));
            return true;
        }

        // "Until end of turn, if a creature would enter and it wasn't cast, exile it instead": whatever fits, while it lasts.
        if (ZoneReplacementOf(replacement) is { Event: EntersUncast or EntersFromExile, Subject: ObjectSelector { Filter: var entering } } uncast)
        {
            Emit(new ZoneReplacementCreated(new ZoneReplacement(uncast.Event, [], uncast.To, expires ?? State.Turn, entering ?? new ObjectFilter(), ctx.Controller)));
            return true;
        }

        // "If a card would be put into your graveyard from anywhere this turn, exile that card instead": whatever fits, while it lasts.
        if (ZoneReplacementOf(replacement) is { Event: "IsPutIntoAGraveyard" or "IsPutIntoAGraveyardFromAnywhere", Subject: ObjectSelector { Quantifier: Quantifier.Any, Filter: var buried } } yard)
        {
            PlayerId? owner = (replacement.Would as ObjectEvent)?.ZoneOwner is PlayerSelector { Kind: PlayerKind.You } ? ctx.Controller : null;
            Emit(new ZoneReplacementCreated(new ZoneReplacement(yard.Event, [], yard.To, expires ?? State.Turn, buried ?? new ObjectFilter(), ctx.Controller, owner)));
            return true;
        }

        // "If a creature would die this turn, exile it instead" (Cry of the Carnarium): any that dies, also one that wasn't there yet. (Not "a creature
        // dealt damage this way", which are those there now.)
        if (ZoneReplacementOf(replacement) is { Event: "Die" or "Dies", Then: null, Subject: ObjectSelector { Quantifier: Quantifier.Any, Count: null, Other: false, Filter: { With: null or { Count: 0 }, Qualifiers: null or { Count: 0 } } dying } } death)
        {
            Emit(new ZoneReplacementCreated(new ZoneReplacement(death.Event, [], death.To, expires ?? State.Turn, dying, ctx.Controller)));
            return true;
        }

        if (ZoneReplacementOf(replacement) is { } zone)
        {
            var subjects = zone.Subject switch
            {
                Self => ctx.Source is { } self ? [self] : [],
                // "If a creature dealt damage this way would die this turn, exile it instead" (Anger of the Gods): every creature
                // that fits, not one picked (one was exiled, after a "Choose", and the other died).
                ObjectSelector { Quantifier: Quantifier.Any, Count: null } any => Resolver.Objects(any with { Quantifier = Quantifier.All }, ctx),
                _ => Resolver.Objects(zone.Subject, ctx),
            };
            var held = subjects.Select(State.Object).Where(x => x is not null).Select(x => (x.Id, x.ZoneChangeCount)).ToImmutableList();
            Emit(new ZoneReplacementCreated(new ZoneReplacement(zone.Event, held, zone.To, expires, Then: zone.Then, Holder: zone.Then is null && zone.Event != ResolvesIntoGraveyard ? null : ctx.Source)));
            return true;
        }

        return false;
    }

    /// <summary>
    /// A damage replacement that changes how much is dealt, to the same recipient by the same source: "it deals double
    /// that damage instead", "it deals that much damage plus 1 instead", "minus 1".
    /// </summary>
    public static (Selector From, Selector To, string Kind, Quantity Amount, Bound Threshold)? DamageModifier(Replacement replacement)
    {
        if (replacement.Would is not WouldHappen { What: DealDamage dealt } would)
            return null;
        // The recipient of the replaced damage is the same as the recipient in the "would" ("to that permanent or player",
        // "to you", "to this creature"); the "would" side is what gets matched, so the instead's recipient is only read for shape.
        if (InsteadEffect(replacement.Instead) is not DealDamage { Portions: [{ Amount: { } amount, To: Reference or Self or PlayerSelector or ObjectSelector or null }] } instead)
            return null;
        if (instead.Source is not (Reference or Self or null))
            return null;
        // "If a source would deal 4 or more damage …": a threshold on the amount that would be dealt; "an amount of noncombat
        // damage less than Ojer Axonil's power": one read as the damage is dealt.
        var threshold = dealt.Portions?.FirstOrDefault()?.Amount;
        if (threshold is not (null or Bound { Value: Fixed or CharacteristicOf }))
            return null;
        var from = dealt.Source is Reference { Binding: { } it } && would.Subject is ObjectSelector { Binding: var named } subject && named == it
            ? subject
            // "A red instant or sorcery spell you control or a red planeswalker you control would deal damage": "it" is either (Pyromancer's Gauntlet).
            : dealt.Source is Reference && would.Subject is Union either ? either
            : dealt.Source ?? would.Subject;
        return ModifiedAmount(amount) ? (from, dealt.Portions?.FirstOrDefault()?.To, dealt.Kind, amount, threshold as Bound) : null;
    }

    /// <summary>
    /// "If a source you control would deal damage this turn, …", "the next time a creature of the chosen type would deal damage to you this turn, …":
    /// whatever fits as damage would be dealt, not one picked as the effect is set up. Only "a source of your choice" is picked then.
    /// </summary>
    static Selector AnyThatFits(Selector from) =>
        from is Union union ? union with { Members = union.Members.Select(AnyThatFits).ToList() }
        : from is ObjectSelector { Quantifier: Quantifier.Any } any && any.Filter?.With?.Any(x => x is ChosenBy) != true ? any with { Quantifier = Quantifier.All } : from;

    /// <summary>"If damage would be dealt to any creature": the recipient where it was named as what the sentence is about.</summary>
    static Selector Named(Selector to, Replacement replacement) =>
        to is Reference { Binding: { } said } && (replacement.Would as WouldHappen)?.Subject is ObjectSelector { Quantifier: Quantifier.Any, Binding: { } named } subject && said == named ? subject : to;

    /// <summary>"It deals that much damage plus x instead, where x is this creature's power": the modifier with its x worked out.</summary>
    public static Replacement ModifierWithX(Replacement replacement, int x)
    {
        var wrapped = replacement.Instead as Instead;
        if ((wrapped is null ? replacement.Instead : wrapped.Effect) is not DealDamage { Portions: [{ Amount: Adjusted { Adjustment: Variable } adjusted } portion] } deals)
            return replacement;
        var dealt = deals with { Portions = [portion with { Amount = adjusted with { Adjustment = new Fixed(x) } }] };
        return replacement with { Instead = wrapped is null ? dealt : wrapped with { Effect = dealt } };
    }

    /// <summary>Whether a replacement stated with an x is a damage modifier the engine reads once the x is known.</summary>
    public static bool StatedModifier(LetVariable stated) =>
        stated.Effect is Replacement replacement && !ReferenceEquals(ModifierWithX(replacement, 0), replacement) && DamageModifier(ModifierWithX(replacement, 0)) is not null;

    /// <summary>The effect a replacement does instead, with or without its "instead" wrapper (the lowering gives both shapes).</summary>
    /// <summary>"You draw that many cards plus one instead": the whole draw, with one card more.</summary>
    static bool DrawsOneMore(Effect instead) =>
        InsteadEffect(instead) is MTGRulesIR.Model.Draw
        {
            Count: Special { Kind: "ThatManyPlusOne" } or Adjusted { Base: Special { Kind: "ThatMany" }, Factor: null, Adjustment: Fixed { Value: 1 }, Minus: false }
        };

    static Effect InsteadEffect(Effect instead) => instead is Instead { Effect: var inner } ? inner : instead;

    /// <summary>Whether a replaced damage amount can be computed from the damage that would be dealt: doubled, tripled, halved, plus or minus a number or a count, or a fixed number.</summary>
    static bool ModifiedAmount(Quantity amount) =>
        amount switch
        {
            Adjusted { Base: Special { Kind: "ThatMuch" } } adjusted => adjusted.Factor is "Twice" or "Thrice" && adjusted.Adjustment is null || adjusted.Factor is null && adjusted.Adjustment is Fixed,
            Scaled { Base: Special { Kind: "ThatMuch" }, Factor: "Twice" or "Thrice" or "Half" } => true,
            Arithmetic { Left: Special { Kind: "ThatMuch" }, Operator: "Plus" or "Minus", Right: not null } => true,
            Fixed => true,
            // "That source deals damage equal to Ojer Axonil's power instead."
            CharacteristicOf => true,
            _ => false,
        };

    /// <summary>The replaced amount for <paramref name="amount"/> of damage, or null when a count in it can't be evaluated.</summary>
    static int? ApplyModifier(Quantity modifier, int amount, EffectContext ctx)
    {
        switch (modifier)
        {
            case Adjusted { Factor: "Twice" }:
                return amount * 2;
            case Adjusted { Factor: "Thrice" }:
                return amount * 3;
            case Adjusted { Adjustment: Fixed by } adjusted:
                return amount + (adjusted.Minus ? -1 : 1) * by.Value;
            case Scaled { Factor: "Twice" }:
                return amount * 2;
            case Scaled { Factor: "Thrice" }:
                return amount * 3;
            case Scaled { Factor: "Half" } half:
                return half.Rounding == "Up" ? (amount + 1) / 2 : amount / 2;
            case Arithmetic arithmetic:
            {
                int? by;
                try { by = Quantities.Evaluate(arithmetic.Right, ctx); }
                catch (NotSupportedException) { return null; }
                return by is null ? null : amount + (arithmetic.Operator == "Minus" ? -by.Value : by.Value);
            }
            case Fixed fixedValue:
                return fixedValue.Value;
            case CharacteristicOf characteristic:
                return Quantities.Evaluate(characteristic, ctx);
            default:
                return null;
        }
    }

    /// <summary>Whether <paramref name="amount"/> satisfies a "4 or more damage" threshold on the damage that would be dealt.</summary>
    static bool MeetsThreshold(Bound threshold, int amount, EffectContext ctx = null) =>
        threshold is null || (threshold.Value is Fixed { Value: var stated } ? stated : ctx is null ? null : Quantities.Evaluate(threshold.Value, ctx)) is { } size
        && threshold.Comparison switch
        {
            Comparison.Greater => amount > size,
            Comparison.GreaterOrEqual => amount >= size,
            Comparison.Less => amount < size,
            Comparison.LessOrEqual => amount <= size,
            _ => amount == size,
        };

    /// <summary>A damage modifier that would apply to one damage: how it changes the amount, the size of damage it's for, the context it's read in, and the shield it rides on if an effect made it.</summary>
    sealed record DamageModifierStep(Quantity Amount, Bound Threshold, EffectContext Ctx, PreventionShield Shield);

    /// <summary>The damage after one modifier: doubled, or more or less by a number. A "next time" modifier is used up.</summary>
    int ApplyStep(DamageModifierStep step, int amount)
    {
        amount = ApplyModifier(step.Amount, amount, step.Ctx) ?? amount;
        if (step.Shield is { OneShot: true } once)
            UseShield(once, 0);
        return Math.Max(0, amount);
    }

    /// <summary>The modifiers on permanents and emblems, and those effects set up, that would apply to the damage <paramref name="source"/> would deal to <paramref name="target"/> (a threshold on the amount is read as each applies).</summary>
    List<DamageModifierStep> Modifiers(ObjectId? source, TargetRef target, bool combat)
    {
        var steps = new List<DamageModifierStep>();
        foreach (var holder in State.Battlefield.Concat(State.Emblems).ToList())
            foreach (var ability in Characteristics.AbilitiesOf(State, holder))
            {
                var (replacement, holds) = CardDefinition.Unwrap(ability) switch
                {
                    ReplacementAbility { Effect: Replacement stated } => (stated, (Condition)null),
                    StaticAbility { Effect: Replacement stated, While: var condition } => (stated, condition),
                    // "Plus x, where x is this creature's power": x as it is now.
                    ReplacementAbility { Effect: LetVariable { Effect: Replacement stated } let } when StatedModifier(let) =>
                        (ModifierWithX(stated, Quantities.Evaluate(let.Definition, EffectContext.Snapshot(State, holder.Controller, holder.Id)) ?? 0), null),
                    _ => (null, null),
                };
                if (replacement is null || DamageModifier(replacement) is not { } modifier)
                    continue;
                if (modifier.Kind == "Combat" && !combat || modifier.Kind == "Noncombat" && combat)
                    continue;
                var ctx = EffectContext.Snapshot(State, holder.Controller, holder.Id);
                if (holds is not null && Conditions.Evaluate(holds, ctx) != true || replacement.Would is WouldHappen { While: { } whilst } && Conditions.Evaluate(whilst, ctx) != true)
                    continue;
                if (!DamageSide(modifier.From, source is { } dealer ? TargetRef.Of(dealer) : null, holder) || !DamageSide(modifier.To, target, holder))
                    continue;
                steps.Add(new DamageModifierStep(modifier.Amount, modifier.Threshold, ctx, null));
            }
        // Modifiers set up by effects for a while ("each time target permanent would deal damage this turn, it deals double that damage instead").
        foreach (var shield in State.ShieldList.Where(x => x.Modifier is not null).ToList())
            if (Applies(shield, source, target, combat))
                steps.Add(new DamageModifierStep(shield.Modifier, shield.Threshold, EffectContext.Snapshot(State, shield.Controller, shield.Source), shield));
        return steps;
    }

    /// <summary>An object of a damage event: a source that left the battlefield deals its damage as it last existed there (608.2h), a token that died or a creature its owner has back.</summary>
    GameObject InDamage(ObjectId id) =>
        State.Object(id) is { Zone: Zone.Battlefield or Zone.Stack } there ? there : State.LastKnownOf(id) is { } left ? left with { Zone = Zone.Battlefield } : State.Object(id);

    /// <summary>Whether a modifier's source or recipient selector means <paramref name="side"/>: "a source you control", "a permanent or player", "an opponent", "this creature".</summary>
    bool DamageSide(Selector selector, TargetRef? side, GameObject holder)
    {
        switch (selector)
        {
            case null or Reference:
                return true;
            case Self:
                return side is { IsObject: true } self && self.Object == holder.Id;
            // "If equipped creature would deal combat damage", "… to equipped creature": the one the holder is on.
            case ObjectSelector { Quantifier: Quantifier.Attached }:
                return side is { IsObject: true } worn && holder.AttachedTo == worn.Object;
            case Union union:
                return union.Members.Any(x => DamageSide(x, side, holder));
            case PlayerSelector players:
                return side is { IsPlayer: true } named && Resolver.Players(State, players, holder.Controller, holder.Id).Contains(named.Player.Value);
            case ObjectSelector objects when side is { IsPlayer: true } player:
            {
                if (objects.Filter?.Kinds?.Any(x => x.Value == nameof(ObjectKind.Player)) != true)
                    return false;
                if (objects.Filter.Qualifiers?.Any(x => x.Quality == "Opponent") == true && player.Player == holder.Controller)
                    return false;
                var whose = objects.Filter.Controller;
                return whose is null || Resolver.Players(State, whose.Player, holder.Controller, holder.Id).Contains(player.Player.Value) != whose.Negated;
            }
            case ObjectSelector objects when side is { IsObject: true } thing && InDamage(thing.Object.Value) is { } obj:
            {
                var kinds = objects.Filter?.Kinds?.Where(x => x.Value != nameof(ObjectKind.Player)).ToList();
                if (objects.Filter?.Kinds is { Count: > 0 } && kinds.Count == 0)
                    return false;
                var filter = (objects.Filter ?? new ObjectFilter()) with { Kinds = kinds is { Count: > 0 } ? kinds : null };
                return Filters.Matches(State, filter, obj, holder.Controller, holder.Id, objects.Other ? holder.Id : null);
            }
            default:
                return false;
        }
    }

    /// <summary>How a shield that prevents a number chosen at random each time says so (<see cref="PreventionShield.Half"/>): "AtRandom:1-3".</summary>
    const string ByLot = "AtRandom:";

    /// <summary>How much of <paramref name="amount"/> a shield that prevents half, or a number chosen at random, prevents.</summary>
    int PreventedPart(string half, int amount, bool asked)
    {
        if (!half.StartsWith(ByLot, StringComparison.Ordinal))
            return half == "Up" ? (amount + 1) / 2 : amount / 2;
        var range = half[ByLot.Length..].Split('-').Select(int.Parse).ToArray();
        return Math.Min(amount, asked ? range[0] : Rng.Next(range[0], range[1] + 1));
    }

    /// <summary>A damage replacement's parts: "the next time target creature would deal damage, prevent that damage", "if damage would be dealt to this creature, prevent that damage. remove a counter".</summary>
    public static (Selector From, Selector To, bool CombatOnly, Effect Then, int? Amount, int AllBut, Selector RedirectTo, bool Optional, string Half, bool KeepDamage)? DamageReplacement(Replacement replacement)
    {
        if (replacement.Would is not WouldHappen { What: DealDamage dealt } would)
            return null;
        // "The next time a source of your choice would deal damage to you this turn, prevent half that damage, rounded down":
        // the shield prevents half of what it meets.
        if (replacement.Instead is PreventDamage { Amount: Scaled { Base: Special { Kind: "ThatMuch" }, Factor: "Half" } scaled } halved)
            return DamageReplacement(replacement with { Instead = halved with { Amount = new Special("All") } }) is { } whole
                ? whole with { Half = scaled.Rounding is "Up" or "RoundedUp" ? "Up" : "Down" } : null;
        // "Prevent x of that damage, where x is a number from 1 to 3 chosen at random each time" (Tornellan Protector).
        if (replacement.Instead is PreventDamage { Amount: RandomNumber { Min: Fixed { Value: var low }, Max: Fixed { Value: var high } } } byLot)
            return DamageReplacement(replacement with { Instead = byLot with { Amount = new Special("All") } }) is { } lot ? lot with { Half = $"{ByLot}{low}-{high}" } : null;
        // "If a source would deal 3 or less damage to this creature, prevent that damage": shields have no threshold yet.
        if (dealt.Portions?.Any(x => x.Amount is not null) == true)
            return null;
        PreventDamage prevent = null;
        Effect then = null;
        Selector redirectTo = null;
        // "You may have that damage dealt to you instead."
        var optional = replacement.Instead is Optional { Effect: Instead or MTGRulesIR.Model.DealDamage or PreventDamage };
        var stated = optional ? ((Optional)replacement.Instead).Effect : replacement.Instead;
        var inner = InsteadEffect(stated);
        // "If damage would be dealt to you, exile that many cards from your graveyard instead. If you can't, you lose the game" (Nefarious Lich).
        var keepDamage = false;
        if (stated is PreventDamage only)
            prevent = only;
        // "If damage would be dealt to this creature, put that many -1/-1 counters on it instead": the damage is
        // prevented and the counters put, "that many" being the damage.
        else if (Replaces(inner))
        {
            prevent = new PreventDamage(Amount: new Special("All"));
            then = inner;
        }
        else if (stated is Sequence { Steps: [var firstStep, Conditional { If: OutcomeCondition { Result: "Cannot" }, Then: GameOutcome { Result: "Lose" } } loseIfCant] } && Replaces(InsteadEffect(firstStep)))
        {
            prevent = new PreventDamage(Amount: new Special("All"));
            then = new Sequence([InsteadEffect(firstStep), loseIfCant]);
        }
        // "Instead that source deals that much damage to you and {this} deals that much damage to that source's controller" (Eye for an Eye).
        else if (inner is Sequence { Steps: [DealDamage { Source: Reference, Portions: [{ Amount: Special { Kind: "ThatMuch" } }] }, DealDamage { Source: Self, Portions: [{ Amount: Special { Kind: "ThatMuch" }, To: PlayerSelector { Kind: PlayerKind.ControllerOf, Of: Reference } }] } mirror] })
        {
            prevent = new PreventDamage(Amount: new Special("All"));
            then = mirror;
            keepDamage = true;
        }
        // "That source deals that damage to you instead", "to its controller", "to itself", "to any target": the same
        // damage sent elsewhere (the same recipient with another amount is a modifier, DamageModifier).
        else if (inner is DealDamage { Portions: [{ Amount: Special { Kind: "ThatMuch" }, To: { } elsewhere }] })
        {
            prevent = new PreventDamage(Amount: new Special("All"));
            redirectTo = elsewhere;
        }
        else if (stated is Sequence { Steps: [PreventDamage first, ..] } sequence)
        {
            prevent = first;
            var rest = sequence.Steps.Skip(1).ToList();
            then = rest.Count == 0 ? null : rest.Count == 1 ? rest[0] : new Sequence(rest);
        }
        // "Prevent all but 1 of that damage."
        var allBut = prevent?.Amount is Adjusted { Base: Special { Kind: "ThatMuch" }, Adjustment: Fixed { Value: > 0 } spared, Minus: true } ? spared.Value : 0;
        if (prevent is null || allBut == 0 && prevent.Amount is not (Special { Kind: "ThatMuch" or "All" } or Fixed or null))
            return null;
        // "If damage would be dealt to this creature", "the next time damage would be dealt to target creature": the subject
        // is the recipient, and any source counts.
        var to = dealt.Portions.FirstOrDefault()?.To;
        var recipientIsSubject = to is Self && would.Subject is Self || to is PlayerSelector && Equals(to, would.Subject) || to is Reference { Binding: { } bound } && would.Subject is ObjectSelector { Binding: var named } && bound == named
            // "If equipped creature would be dealt damage, prevent that damage" (Panther Habit): it was taken for the source.
            || to is ObjectSelector { Binding: { } dealtTo } && would.Subject is ObjectSelector { Binding: var saidToBe } && dealtTo == saidToBe
            // "The next time damage would be dealt to this creature and/or you this turn."
            || to is Union recipients && would.Subject is Union subjects && recipients.Members.SequenceEqual(subjects.Members);
        // "If an instant or sorcery spell of the chosen color would deal damage to you, it deals that damage to its controller instead" (Harsh Judgment): that spell.
        var from = dealt.Source is Reference { Binding: { } dealer } && would.Subject is ObjectSelector { Binding: var saidOf } && saidOf == dealer ? would.Subject : dealt.Source ?? (recipientIsSubject ? null : would.Subject);
        return (from, to, dealt.Kind == "Combat", then, prevent.Amount is Fixed { Value: var some } ? some : null, allBut, redirectTo, optional, null, keepDamage);

        // What can stand in for the damage: counters, milling, exile, sacrifice, destruction, or a sequence of those.
        static bool Replaces(Effect effect) =>
            // ("For each 1 damage that would be dealt to you, you remove an echo counter from this enchantment instead": RemoveCounters.)
            effect is PutCounters or RemoveCounters or Mill or Exile or MTGRulesIR.Model.Sacrifice or MTGRulesIR.Model.Destroy || effect is Sequence { Steps.Count: > 0 } steps && steps.Steps.All(Replaces);
    }

    /// <summary>
    /// A zone replacement's parts: "if this creature would die, exile it instead", "reveal it and shuffle it into its
    /// owner's library instead", "exile it instead. when you do, create a token", "you may put it on top of its owner's
    /// library instead". The move itself, where in the library it goes, whether the library is then shuffled, what else
    /// happens (reveal, a token, life), and whether the holder may decline.
    /// </summary>
    public static (Selector Subject, string Event, Zone To, int Position, bool Shuffle, Effect Then, bool Optional)? ZoneReplacementOf(Replacement replacement)
    {
        if (replacement.Would is not ObjectEvent { Events: [var name, ..] } would)
            return null;
        // "If a creature would enter and it wasn't cast, exile it instead."
        if (name is "EntersTheBattlefield" or "Enters" && would is { While: WasCast { Negated: true }, Subject: ObjectSelector { Quantifier: Quantifier.Any } } && replacement.Instead is Exile { Objects: Reference })
            return (would.Subject, EntersUncast, Zone.Exile, -1, false, null, false);
        if (name == EntersFromExile && replacement.Instead is ShuffleInto)
            return (would.Subject, EntersFromExile, Zone.Library, -1, true, null, false);
        if (!ZoneEvents.Contains(name))
            return null;
        var optional = replacement.Instead is Optional;
        var stated = InsteadEffect(optional ? ((Optional)replacement.Instead).Effect : replacement.Instead);
        var steps = stated is Sequence sequence ? sequence.Steps.ToList() : [stated];
        Zone? to = null;
        var position = -1;
        var shuffle = false;
        List<Effect> then = [];
        foreach (var step in steps)
        {
            var move = InsteadEffect(step);
            var destination = move switch
            {
                Exile => Zone.Exile,
                ChangeZone { To.Zone: var zone } when Enum.TryParse<Zone>(zone, out var parsed) => parsed,
                ShuffleInto => Zone.Library,
                _ => (Zone?)null,
            };
            if (destination is { } found && to is null)
            {
                to = found;
                shuffle = move is ShuffleInto;
                position = move switch { ChangeZone { To.Position: nameof(Position.Top) } => 0, ChangeZone { To.Position: "Third" } => 2, ChangeZone { To.Position: nameof(Position.Bottom) } => int.MaxValue, _ => -1 };
                if (move is Exile { WithCounters: { } withCounters })
                    then.Add(new PutCounters(new Reference(null, "it"), withCounters));
                continue;
            }
            then.Add(step);
        }
        // ("Return it to its owner's hand instead. Until that player's next turn, … can't play it": a play restriction after.)
        if (to is null || then.Any(x => x is not (Reveal or CreateTokens or GainLife or LoseLife or MTGRulesIR.Model.Draw or PutCounters or ExtraTurn or Optional or Conditional or CantPlay
            // "Exile that spell instead … if you do, it becomes plotted."
            or BecomesAspect { Aspects: [{ Value: "Plotted" }], Negated: false }
            // "Exile that card instead … if you do, return it to your hand at the beginning of the next end step" (Feather, the Redeemed).
            or Delayed
            // "Exile it instead. When you do, create a 2/2 green Wolf creature token" (Head of the Hunt).
            or WhenDone)))
            return null;
        return (would.Subject ?? new Self(), name, to.Value, position, shuffle, then.Count == 0 ? null : then.Count == 1 ? then[0] : new Sequence(then), optional);
    }

    /// <summary>Where a move really goes after the replacements that apply, with what the replacement adds: a library position, a shuffle, a follow-up effect read from its holder.</summary>
    sealed record Redirection(Zone Zone, int Position = -1, bool Shuffle = false, Effect Then = null, GameObject Holder = null);

    /// <summary>Where a move to <paramref name="zone"/> really goes, after the replacements that apply: one-shot ones for this object and static ones on permanents.</summary>
    Zone Redirect(GameObject obj, Zone zone, bool countered) => RedirectWith(obj, zone, countered).Zone;

    /// <summary>"If this creature would enter and it wasn't cast or no mana was spent to cast it, exile it instead": a card's
    /// replacement of its own entering, read from the entering card (RedirectWith).</summary>
    public static bool IsSelfEnterExile(Replacement replacement) =>
        replacement is { Would: ObjectEvent { Subject: Self, Events: ["EntersTheBattlefield" or "Enters"] }, Instead: Exile { Objects: Self }, Duration: null, NextTime: false };

    /// <summary>The creatures state-based actions are destroying together, as they were (Game.CheckStateBasedActions).</summary>
    List<GameObject> _diesTogether;

    /// <summary>"If {this} would be put into a graveyard from anywhere, … instead" (Legacy Weapon, Nexus of Fate): said by a card of itself.</summary>
    public static bool OwnWayOutOfGraveyards(Replacement replacement) =>
        ZoneReplacementOf(replacement) is { Subject: Self, Event: "IsPutIntoAGraveyard" or "IsPutIntoAGraveyardFromAnywhere", Optional: false };

    Redirection RedirectWith(GameObject obj, Zone zone, bool countered)
    {
        bool Fits(string name) => name switch
        {
            // (700.4: any permanent dies that is put into a graveyard from the battlefield; whether a creature must it be, what would die says.
            // A planeswalker that "would die this turn" too: Chandra, Awakened Inferno.)
            "Die" or "Dies" => obj.Zone == Zone.Battlefield && zone == Zone.Graveyard,
            "IsPutIntoAGraveyard" or "IsPutIntoAGraveyardFromAnywhere" => zone == Zone.Graveyard,
            "IsPutIntoAGraveyardFromTheBattlefield" => obj.Zone == Zone.Battlefield && zone == Zone.Graveyard,
            ResolvesIntoGraveyard => obj.Zone == Zone.Stack && zone == Zone.Graveyard && !countered && obj.Id != _countering,
            "LeaveTheBattlefield" or "LeavesTheBattlefield" => obj.Zone == Zone.Battlefield && zone != Zone.Battlefield,
            "Countered" => countered,
            "LeaveTheStack" => obj.Zone == Zone.Stack,
            EntersUncast => zone == Zone.Battlefield && obj.Zone is not (Zone.Battlefield or Zone.Stack),
            EntersFromExile => zone == Zone.Battlefield && (obj.Zone == Zone.Exile || obj.Zone == Zone.Stack && obj.WasCastWith("FromExile")),
            _ => false,
        };

        // What would enter is judged as the permanent it would be.
        GameObject Judged(string name) => name is EntersUncast or EntersFromExile ? obj with { Zone = Zone.Battlefield } : obj;

        // "If a card would be put into a graveyard from anywhere": a permanent or a spell on its way there is also judged as the card it would be.
        bool Named(ObjectFilter filter, string name, PlayerId you, ObjectId? source, ObjectId? other) =>
            Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, Judged(name), you, source, other)
            // (But not as "a creature card not on the battlefield", Anafenza, the Foremost: a creature token that dies.)
            || name is "IsPutIntoAGraveyard" or "IsPutIntoAGraveyardFromAnywhere" && (obj.Zone == Zone.Stack || obj.Zone == Zone.Battlefield && filter?.Qualifiers?.Any(x => x is { Quality: nameof(Distinction.NotOnTheBattlefield), Negated: false }) != true)
                && Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, obj with { Zone = Zone.Graveyard }, you, source, other);

        // "If this creature would enter and it wasn't cast or no mana was spent to cast it, exile it instead" (Primeval Spawn):
        // the entering card's own replacement, judged before it's on the battlefield.
        if (zone == Zone.Battlefield && obj.Zone != Zone.Battlefield)
            foreach (var own in obj.Card.Abilities.Select(CardDefinition.Unwrap).OfType<ReplacementAbility>())
                if (own.Effect is Replacement { Would: ObjectEvent { While: var unless } } self && IsSelfEnterExile(self)
                    && (unless is null || Conditions.Evaluate(unless, EffectContext.Snapshot(State, obj.Controller, obj.Id)) == true))
                    return new Redirection(Zone.Exile);

        if (Fits(ResolvesIntoGraveyard) && PromisedTo(obj, NextSpellReturns).Any())
            return new Redirection(Zone.Hand);

        foreach (var replacement in State.ZoneReplacementList)
            if (replacement.To != zone && Fits(replacement.Event) && (replacement.Owner is null || replacement.Owner == obj.Owner)
                && (replacement.Objects.Contains((obj.Id, obj.ZoneChangeCount)) || replacement.Any is { } any && Named(any, replacement.Event, replacement.Controller ?? obj.Controller, null, null)))
                return new Redirection(replacement.To, replacement.Position, replacement.Event == EntersFromExile, Then: replacement.Then,
                    Holder: replacement.Holder is { } holder ? State.Object(holder) ?? State.LastKnownOf(holder) : null);

        // "If Legacy Weapon would be put into a graveyard from anywhere, … instead": from the hand, the library or the stack the card says so itself.
        if (obj.Zone != Zone.Battlefield && zone == Zone.Graveyard)
            foreach (var own in obj.Card.Abilities.Select(CardDefinition.Unwrap).OfType<ReplacementAbility>())
                if (own.Effect is Replacement said && OwnWayOutOfGraveyards(said) && ZoneReplacementOf(said) is { } itself)
                    return new Redirection(itself.To, itself.Position, itself.Shuffle, itself.Then, obj);

        // (With those leaving with it, as they were: 704.3, the creatures state-based actions destroy die at once.)
        var holders = State.Battlefield.ToList();
        if (_diesTogether is { Count: > 0 } together)
            holders.AddRange(together.Where(x => State.Object(x.Id)?.Zone != Zone.Battlefield));
        foreach (var source in holders)
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<ReplacementAbility>())
                if (ability.Effect is Replacement replacement && ZoneReplacementOf(replacement) is { } found && found.To != zone && Fits(found.Event))
                {
                    var applies = found.Subject switch
                    {
                        Self => obj.Id == source.Id,
                        ObjectSelector selector => Named(selector.Filter, found.Event, source.Controller, source.Id, selector.Other ? source.Id : null),
                        _ => false,
                    };
                    if (!applies)
                        continue;
                    // "… and it wasn't cycled" (Abandoned Sarcophagus): the card being discarded to pay for its cycling now.
                    if ((replacement.Would as ObjectEvent)?.While is WasCycled cycled && _beingCycled == obj.Id == cycled.Negated)
                        continue;
                    // "Would be put into your graveyard", "… into an opponent's graveyard": whose card it is.
                    if ((replacement.Would as ObjectEvent)?.ZoneOwner is PlayerSelector whose && !(whose.Kind switch
                        {
                            PlayerKind.You => obj.Owner == source.Controller,
                            PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.YourOpponents => obj.Owner != source.Controller,
                            // "Would be put into enchanted player's graveyard" (Wheel of Sun and Moon).
                            PlayerKind.EnchantedPlayer => obj.Owner == source.AttachedToPlayer,
                            _ => true,
                        }))
                        continue;
                    // "You may put it on top of its owner's library instead."
                    if (found.Optional && !Decide(new YesNo(source.Controller, $"Put {obj.Card.Name} into {found.To} instead of {zone}?")).Yes)
                        continue;
                    return new Redirection(found.To, found.Position, found.Shuffle, found.Then, source);
                }

        return new Redirection(zone);
    }

    /// <summary>
    /// The damage replacement a permanent states, with what its shield reads apart from it: the x it's stated with ("prevent
    /// x of that damage, where x is the number of creatures you control"), a threshold on the damage ("if a source would
    /// deal 3 or less damage"), and half the damage ("prevent half that damage, rounded up").
    /// </summary>
    public static (Replacement Replacement, LetVariable Variable, Bound Threshold, string Half)? StatedShield(Effect effect)
    {
        var variable = effect as LetVariable;
        if ((variable is null ? effect : variable.Effect) is not Replacement { Would: WouldHappen { What: DealDamage dealt } would } replacement)
            return null;
        Bound threshold = null;
        if (dealt.Portions is [{ Amount: Bound { Value: Fixed } bound } portion])
        {
            threshold = bound;
            replacement = replacement with { Would = would with { What = dealt with { Portions = [portion with { Amount = null }] } } };
        }
        string half = null;
        if (replacement.Instead is PreventDamage { Amount: Scaled { Base: Special { Kind: "ThatMuch" }, Factor: "Half" } scaled } halved)
        {
            half = scaled.Rounding == "Up" ? "Up" : "Down";
            replacement = replacement with { Instead = halved with { Amount = new Special("All") } };
        }
        return DamageReplacement(variable is null ? replacement : replacement with { Instead = WithX(replacement.Instead, 0) }) is null ? null : (replacement, variable, threshold, half);
    }

    /// <summary>"Prevent x of that damage" with its x worked out.</summary>
    static Effect WithX(Effect instead, int x) =>
        instead switch
        {
            PreventDamage { Amount: Variable } prevent => prevent with { Amount = new Fixed(x) },
            Optional { Effect: PreventDamage { Amount: Variable } prevent } optional => optional with { Effect = prevent with { Amount = new Fixed(x) } },
            // "Remove a +1/+1 counter from it and prevent that 1 damage" for each 1 damage while it has one: x of it prevented, then what goes with it.
            Sequence { Steps: [PreventDamage { Amount: Variable } prevent, ..] } sequence => sequence with { Steps = [prevent with { Amount = new Fixed(x) }, .. sequence.Steps.Skip(1)] },
            _ => instead,
        };

    /// <summary>Prevention stated as a replacement by permanents on the battlefield ("if damage would be dealt to this creature, prevent that damage").</summary>
    IEnumerable<PreventionShield> ReplacementShields()
    {
        foreach (var source in State.Battlefield.Concat(State.Emblems).ToList())
            foreach (var ability in Characteristics.AbilitiesOf(State, source))
            {
                var (effect, holds) = ability switch
                {
                    ReplacementAbility { Effect: var replaces } => (replaces, (Condition)null),
                    StaticAbility { Effect: (Replacement or LetVariable { Effect: Replacement }) and var replaces, While: var condition } => (replaces, condition),
                    _ => (null, null),
                };
                if (effect is null || StatedShield(effect) is not { } stated)
                    continue;
                var standing = EffectContext.Snapshot(State, source.Controller, source.Id);
                if (holds is not null && Conditions.Evaluate(holds, standing) != true)
                    continue;
                var replacement = stated.Replacement;
                // "Where x is the number of clerics you control": counted as the damage would be dealt.
                if (stated.Variable is { } let)
                {
                    var x = Quantities.Evaluate(let.Definition, standing) ?? 0;
                    if (x <= 0)
                        continue;
                    replacement = replacement with { Instead = WithX(replacement.Instead, x) };
                }
                if (DamageReplacement(replacement) is { } damage)
                {
                    ImmutableList<TargetRef> FixedOf(Selector selector) =>
                        selector switch
                        {
                            Self => [TargetRef.Of(source.Id)],
                            ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedTo is { } host => [TargetRef.Of(host)],
                            // An equipment attached to nothing (Shield of the Realm): no creature, rather than any.
                            ObjectSelector { Quantifier: Quantifier.Attached } when source.AttachedToPlayer is null => [],
                            PlayerSelector { Kind: PlayerKind.You } => [TargetRef.Of(source.Controller)],
                            _ => null,
                        };
                    var to = FixedOf(damage.To);
                    var from = FixedOf(damage.From);
                    var (redirectTo, rule) = damage.RedirectTo switch
                    {
                        null => ((ImmutableList<TargetRef>)null, (string)null),
                        Reference => (null, "Source"),
                        PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Reference } => (null, "SourceController"),
                        var fixedTo => (FixedOf(fixedTo), null),
                    };
                    if (damage.RedirectTo is not null && redirectTo is not { Count: > 0 } && rule is null)
                        continue;
                    yield return new PreventionShield(0, source.Controller, source.Id, damage.Amount, damage.CombatOnly, to, to is null ? damage.To : null,
                        from?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), from is null ? damage.From : null, null, false, damage.Then,
                        redirectTo, damage.AllBut, rule, damage.Optional, Threshold: stated.Threshold, Half: stated.Half,
                        // "If noncombat damage would be dealt to this creature."
                        NoncombatOnly: replacement.Would is WouldHappen { What: MTGRulesIR.Model.DealDamage { Kind: "Noncombat" } },
                        // "If damage would be dealt to this creature while it has a +1/+1 counter on it."
                        Holds: (replacement.Would as WouldHappen)?.While, Origin: ability)
                    {
                        // "If equipped creature would be dealt damage, prevent that damage and put that many +1/+1 counters on it" (Panther Habit).
                        Held = to is { Count: > 0 } && damage.To is ObjectSelector { Binding: { } itsName } ? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty.Add(itsName, to) : null,
                    };
                }
            }
    }
}
