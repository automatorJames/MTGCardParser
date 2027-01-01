using System.Runtime.CompilerServices;

namespace MTGEngine.Core;

/// <summary>
/// Replacement effects a permanent states that stand while it's on the battlefield and change what happens as it
/// happens: "if you would gain life, you gain twice that much life instead", "if one or more +1/+1 counters would be
/// put on a creature you control, that many plus one are put on it instead", "if one or more tokens would be created
/// under your control, twice that many of those tokens are created instead", and a permanent's own "if this land would
/// enter, sacrifice a forest instead. If you do, put this land onto the battlefield. If you don't, put it into its
/// owner's graveyard."
/// </summary>
public sealed partial class Game
{
    static readonly ConditionalWeakTable<CardDefinition, (Replacement Replacement, Condition While)[]> _standingByCard = new();

    /// <summary>The standing replacements a card states, found once per definition.</summary>
    static (Replacement Replacement, Condition While)[] StandingOf(CardDefinition card) =>
        _standingByCard.GetValue(card, static stated => stated.Abilities.Select(StandingIn).Where(x => x.Replacement is not null).ToArray());

    /// <summary>A standing replacement an ability states, and the condition it holds under ("solved — if one or more tokens would be created …").</summary>
    static (Replacement Replacement, Condition While) StandingIn(Ability ability) =>
        ability switch
        {
            // (Under a level or class level, it holds from that level on.)
            ReplacementAbility { Effect: Replacement replacement } stated when IsStandingReplacement(replacement) => (replacement, Levels.GateOf(stated)),
            StaticAbility { Effect: Replacement replacement } statics when IsStandingReplacement(replacement) => (replacement, statics.While),
            _ => (null, null),
        };

    static Effect Unwrapped(Effect effect) => effect is Instead instead ? instead.Effect : effect;

    /// <summary>The counters put instead, and what else the replacement does then ("instead you get one poison counter and you can't get additional poison counters this turn").</summary>
    static (PutCounters Put, IEnumerable<Effect> Then) PutInstead(Effect instead) =>
        Unwrapped(instead) switch
        {
            PutCounters put => (put, []),
            Sequence { Steps: { Count: > 0 } steps } when Unwrapped(steps[0]) is PutCounters put => (put, steps.Skip(1)),
            _ => (null, []),
        };

    /// <summary>Whether a replacement is one the engine applies from the battlefield as life is gained, counters are put or tokens are created.</summary>
    public static bool IsStandingReplacement(Replacement replacement) =>
        replacement is { Duration: null or DuringPhase { Phase.Phase: "Turn" }, Would: WouldHappen would }
        // ("The next time you would lose the game this turn": held by the spell that said it, until it's used, ReplaceLoss.)
        && (!replacement.NextTime || would.What is GameOutcome { Result: "Lose" })
        // "The first time you would create one or more tokens each turn, you may instead …": a condition on the event, read where tokens are substituted.
        && (would.While is null || would is { While: FromModular, What: PutCounters } || would.What is CreateTokens && TokenSubstitutes(replacement.Instead) is not null)
        && (would.What, Unwrapped(replacement.Instead)) switch
        {
            // "If you would proliferate, proliferate twice instead."
            (KeywordAction { Actions: [{ Keyword: "Proliferate" }] }, KeywordAction { Actions: [{ Keyword: "Proliferate" }] } or ForEachOf { Count: Fixed { Value: 2 }, Effect: KeywordAction { Actions: [{ Keyword: "Proliferate" }] } }) => would.Subject is null or PlayerSelector,
            // "If you would roll one or more dice, instead roll that many dice plus one and ignore the lowest roll."
            (RollDice, RollDice { IgnoreLowest: > 0 }) => would.Subject is null or PlayerSelector,
            // "If you would flip a coin, instead flip two coins and ignore one."
            (FlipCoin, FlipCoin { Ignored: > 0 }) => would.Subject is null or PlayerSelector,
            // "If you would copy a spell one or more times, instead copy it that many times plus an additional time."
            (MTGRulesIR.Model.CopySpell, MTGRulesIR.Model.CopySpell { Times: Adjusted { Adjustment: Fixed { Value: 1 } } }) => would.Subject is PlayerSelector { Kind: PlayerKind.You },
            // "If an opponent would lose life during your turn, they lose twice that much life instead."
            (LoseLife { Player: null or PlayerSelector or Reference }, LoseLife { Amount: not null }) => would.Subject is null or PlayerSelector,
            // "If an opponent would mill one or more cards, they mill that many cards plus four instead."
            (Mill { Player: null or PlayerSelector or Reference }, Mill { Count: not null }) => would.Subject is null or PlayerSelector,
            (GainLife { Player: null or PlayerSelector or Reference }, GainLife or LoseLife or MTGRulesIR.Model.Draw) => would.Subject is null or PlayerSelector,
            // "If this creature would be destroyed, regenerate it", "if enchanted land would be destroyed, instead sacrifice this aura and …".
            (Destroy { Manner: null }, { } saving) => would.Subject is null or Self or ObjectSelector { Quantifier: Quantifier.Attached }
                && saving is Regenerate { Objects: null or Self or Reference } or Sequence,
            // "If you would lose unspent mana, that mana becomes colorless instead."
            (LoseUnspentMana { Player: null or PlayerSelector }, ManaBecomes) => would.Subject is null or PlayerSelector,
            (PutCounters { Counters: not null } put, _) => PutInstead(replacement.Instead).Put is { Counters.Count: not null } && CountersGoOn(would, put) is not null,
            (CreateTokens { Token: TokenSpec }, CreateTokens { Token: ThoseTokens, Count: not null }) => would.Subject is null or PlayerSelector,
            // "If an opponent would search a library, that player searches the top four cards of that library instead" (SearchDepth).
            (SearchLibrary, SearchLibrary { Wanted: [ObjectSelector { Quantifier: Quantifier.Count, Count: not null, Filter.Qualifiers: [{ Vocabulary: "Position", Quality: "Top" }] }] }) => would.Subject is PlayerSelector,
            // "That many 4/4 white angel creature tokens with flying and vigilance are created instead", "you may instead create
            // that many 2/2 green cat creature tokens with haste or that many 3/1 green dog creature tokens with vigilance".
            (CreateTokens { Token: TokenSpec }, _) when TokenSubstitutes(replacement.Instead) is not null => would.Subject is null or PlayerSelector,
            // "Each token that would be created under an opponent's control this turn is created under your control instead".
            (CreateTokens { Token: TokenSpec }, CreateTokens { Token: ThoseTokens, Count: null, PerEach: null, Player: PlayerSelector }) => would.Subject is PlayerSelector,
            // "Those tokens plus a 1/1 white soldier creature token are created instead".
            (CreateTokens { Token: TokenSpec }, Sequence { Steps: [CreateTokens { Token: ThoseTokens }, CreateTokens { Token: TokenSpec }] }) => would.Subject is null or PlayerSelector,
            // "If you would create a food token, instead create a food token and a treasure token": the same, the token named again.
            // ("If you would create a clue, food, or treasure token, instead create one of each", a replacement for each of the three.)
            (CreateTokens { Token: TokenSpec { Predefined: not null } each }, Sequence { Steps: { Count: > 2 } several })
                when several.All(x => x is CreateTokens { Token: TokenSpec { Predefined: not null }, Count: null or Fixed { Value: 1 } }) && several[0] is CreateTokens { Token: TokenSpec { Predefined: var first } } && first == each.Predefined
                => would.Subject is null or PlayerSelector,
            (CreateTokens { Token: TokenSpec { Predefined: not null } wanted }, Sequence { Steps: [CreateTokens { Token: TokenSpec { Predefined: not null } again, Count: null or Fixed { Value: 1 } }, CreateTokens { Token: TokenSpec }] })
                when again.Predefined == wanted.Predefined => would.Subject is null or PlayerSelector,
            // "If you would lose the game, instead exile this creature and your life total becomes equal to your starting life total" (Exquisite Archangel).
            (GameOutcome { Result: "Lose" }, _) => would.Subject is null or PlayerSelector,
            // "If a spell or ability you control would counter a spell, instead exile that spell and you may play that card without paying its mana cost" (Guile).
            (MTGRulesIR.Model.CounterSpell, _) => would.Subject is ObjectSelector,
            // "If a permanent with a wind counter on it would untap during its controller's untap step, remove all wind counters from it instead."
            (Untap { During: DuringPhase { Phase.Phase: "UntapStep" or "Untap" } }, RemoveCounters { Objects: Reference }) => would.Subject is ObjectSelector,
            (Untap { Objects: Self, During: DuringPhase { Phase.Phase: "UntapStep" } }, Conditional { Then: Sequence { Steps: [RemoveCounters { Objects: Self }, Untap { Objects: Self }] }, Else: null }) => would.Subject is Self,
            _ => false,
        };

    /// <summary>"If a creature would enter the battlefield under an opponent's control this turn, it enters under your control instead" (Gather Specimens).</summary>
    public static bool IsEnterControlReplacement(Replacement replacement) =>
        replacement is { Would: ObjectEvent { Events: ["EntersTheBattlefield" or "Enters"], Subject: ObjectSelector, UnderControlOf: PlayerSelector }, Instead: var instead }
        && Unwrapped(instead) is EntersBattlefield { Objects: Reference or ObjectSelector };

    readonly HashSet<ObjectId> _replacingLoss = [];

    /// <summary>Replaces a player losing the game ("if you would lose the game, instead exile this creature and your life total becomes equal to your starting life total").</summary>
    public bool ReplaceLoss(PlayerId player)
    {
        foreach (var (replacement, would, holder) in Standing<GameOutcome>().ToList())
        {
            if (would.What is not GameOutcome { Result: "Lose" } || _replacingLoss.Contains(holder.Id))
                continue;
            if (!Resolver.Players(State, would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), holder.Controller, holder.Id).Contains(player))
                continue;
            _replacingLoss.Add(holder.Id);
            try
            {
                // "The next time you would lose the game this turn": used up by this one.
                if (replacement.NextTime && State.Temporary.FirstOrDefault(x => x.Abilities?.Any(a => a is ReplacementAbility once && ReferenceEquals(once.Effect, replacement)) == true) is { } spent)
                    Emit(new TemporaryEffectEnded(spent));
                Interpreter.Execute(Unwrapped(replacement.Instead), StandingContext(holder, 0, TargetRef.Of(player)));
                return true;
            }
            finally
            {
                _replacingLoss.Remove(holder.Id);
            }
        }
        return false;
    }

    /// <summary>Replaces a spell being countered ("if a spell or ability you control would counter a spell, instead exile that spell and you may play that card without paying its mana cost").</summary>
    bool ReplaceCounter(ObjectId spell, PlayerId by)
    {
        foreach (var (replacement, would, holder) in Standing<MTGRulesIR.Model.CounterSpell>().ToList())
        {
            if (would.What is not MTGRulesIR.Model.CounterSpell counter || holder.Controller != by)
                continue;
            var bindings = new Dictionary<string, ImmutableList<TargetRef>>();
            if (counter.Objects is ObjectSelector { Binding: { } binding })
                bindings[binding] = [TargetRef.Of(spell)];
            var ctx = new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), 0, bindings, Last: [TargetRef.Of(spell)]);
            Interpreter.Execute(Unwrapped(replacement.Instead), ctx);
            return true;
        }
        return false;
    }

    /// <summary>Who controls a permanent entering the battlefield after standing/held control replacements ("if a creature would enter under an opponent's control this turn, it enters under your control instead").</summary>
    PlayerId EnterControllerInstead(GameObject obj, PlayerId controller)
    {
        var entering = obj with { Zone = Zone.Battlefield, Controller = controller };
        foreach (var kept in State.Temporary)
        {
            if (!kept.Standing || kept.Abilities is not { Count: > 0 } || !kept.ActiveIn(State) || (State.Object(kept.Target) ?? State.LastKnownOf(kept.Target)) is not { } holder)
                continue;
            var you = kept.WhileController ?? holder.Controller;
            foreach (var ability in kept.Abilities)
                if (ability is ReplacementAbility { Effect: Replacement { Would: ObjectEvent { Subject: ObjectSelector subject, UnderControlOf: PlayerSelector under } } rep }
                    && IsEnterControlReplacement(rep)
                    && Resolver.Players(State, under, you, holder.Id).Contains(controller)
                    && Filters.Matches(State, (subject.Filter ?? new ObjectFilter()) with { Zone = null }, entering, you, holder.Id))
                    controller = you;
        }
        return controller;
    }

    /// <summary>"If an effect would put …": the event's subject marked as an effect (the lowering's <c>Effect</c> object kind), not a player.</summary>
    public static bool ByAnEffect(WouldHappen would) =>
        would.Subject is ObjectSelector { Filter.Kinds: [{ Value: "Effect" }] };

    /// <summary>What the counters of a "would be put on" are put on: the permanents or players the event names, or its subject where the event refers back to it.</summary>
    static Selector CountersGoOn(WouldHappen would, PutCounters put) =>
        put.Objects switch
        {
            ObjectSelector or Self or PlayerSelector or Union => put.Objects,
            null or Reference when would.Subject is ObjectSelector or Self or PlayerSelector => would.Subject,
            null when would.Subject is null => new Self(),
            _ => null,
        };

    /// <summary>The standing replacements on the battlefield for one kind of event, each with the permanent stating it.</summary>
    IEnumerable<(Replacement Replacement, WouldHappen Would, GameObject Holder)> Standing<T>() where T : Effect
    {
        foreach (var holder in State.Battlefield.Concat(State.Emblems))
        {
            var stated = StandingOf(holder.Card);
            if (stated.Length == 0 || holder.FaceDown)
                continue;
            foreach (var (replacement, held) in stated)
                if (replacement.Would is WouldHappen { What: T } would && !State.Temporary.Any(x => x.Target == holder.Id && x.LosesAbilities)
                    && (held is null || Conditions.Evaluate(held, EffectContext.Snapshot(State, holder.Controller, holder.Id)) == true)
                    // "During your turn": while it's a turn of whose it names.
                    && (replacement.Duration is not DuringPhase { Phase.Whose: { } whose } || Resolver.Players(State, whose, holder.Controller, holder.Id).Contains(State.ActivePlayer)))
                    yield return (replacement, would, holder);
        }
        // "Until end of turn, if one or more tokens would be created under your control, …": what an effect set up for the
        // turn, held by its source's card from the side of whoever controlled the effect.
        foreach (var kept in State.Temporary)
        {
            if (!kept.Standing || kept.Abilities is not { Count: > 0 } || !kept.ActiveIn(State) || (State.Object(kept.Target) ?? State.LastKnownOf(kept.Target)) is not { } holder)
                continue;
            foreach (var ability in kept.Abilities)
                if (ability is ReplacementAbility { Effect: Replacement { Would: WouldHappen { What: T } would } replacement })
                    yield return (replacement, would, holder with { Controller = kept.WhileController ?? holder.Controller });
        }
    }

    /// <summary>How many times <paramref name="player"/> proliferates for one proliferate: twice for each "proliferate twice instead".</summary>
    public int ProliferateTimes(PlayerId player) =>
        1 << Math.Min(8, Standing<KeywordAction>().Count(x => x.Would.What is KeywordAction { Actions: [{ Keyword: "Proliferate" }] }
            && Resolver.Players(State, x.Would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), x.Holder.Controller, x.Holder.Id).Contains(player)));

    /// <summary>
    /// "If a creature you control would connive, instead you draw a card, then that creature connives", "… would explore,
    /// instead you scry 1, then that creature explores": the replacement of such a line, which adds something before the
    /// action and leaves the action as it was.
    /// </summary>
    public static Replacement BeforeAction(Effect effect) =>
        effect is Sequence
        {
            Steps: [Replacement { Duration: null, NextTime: false, Would: WouldHappen { While: null, Subject: ObjectSelector, What: KeywordAction { Actions: [{ Keyword: var would }] } } } replacement,
                KeywordAction { Actions: [{ Keyword: var then }], Objects: Reference }]
        } && would == then && would is "Connive" or "Explore" ? replacement : null;

    /// <summary>What permanents have done before <paramref name="creature"/> does a keyword action ("instead you draw a card, then that creature connives").</summary>
    public void BeforeActing(string keyword, ObjectId creature)
    {
        if (State.Object(creature) is not { Zone: Zone.Battlefield } acting)
            return;
        // "Instead it explores, then it explores again": what it does before is the same action, to which each such effect applies but once (614.5).
        var outer = _appliedBeforeActing;
        try
        {
            foreach (var holder in State.Battlefield.ToList())
                foreach (var ability in Characteristics.AbilitiesOf(State, holder).OfType<ReplacementAbility>())
                    if (!_appliedBeforeActing.Contains((holder.Id, ability))
                        && ability.Effect is Replacement { Would: WouldHappen { Subject: ObjectSelector subject, What: KeywordAction { Actions: [{ Keyword: var named }] } } } replacement
                        && named == keyword && Characteristics.Covers(State, subject, holder, acting))
                    {
                        _appliedBeforeActing = _appliedBeforeActing.Add((holder.Id, ability));
                        Interpreter.Execute(Unwrapped(replacement.Instead), StandingContext(holder, 1, TargetRef.Of(creature)));
                    }
        }
        finally { _appliedBeforeActing = outer; }
    }

    ImmutableHashSet<(ObjectId Holder, ReplacementAbility Ability)> _appliedBeforeActing = [];

    /// <summary>
    /// Whether a permanent untaps in its controller's untap step, or a standing replacement does something else instead ("if a
    /// permanent with a wind counter on it would untap during its controller's untap step, remove all wind counters from it instead").
    /// </summary>
    bool UntapsInUntapStep(GameObject permanent)
    {
        foreach (var (replacement, would, holder) in Standing<Untap>().ToList())
            if (would.Subject is ObjectSelector subject && Characteristics.Covers(State, subject, holder, permanent))
            {
                Interpreter.Execute(Unwrapped(replacement.Instead), StandingContext(holder, 0, TargetRef.Of(permanent.Id)));
                return false;
            }
        // The same, given to it by something else ("enchanted creature has 'if this creature would untap during your untap step, …'").
        foreach (var given in Characteristics.AbilitiesOf(State, permanent).OfType<ReplacementAbility>())
            if (!permanent.Card.Abilities.Contains(given) && given.Effect is Replacement { Would: WouldHappen { Subject: Self, What: MTGRulesIR.Model.Untap }, Instead: var instead })
            {
                Interpreter.Execute(Unwrapped(instead), StandingContext(permanent, 0, TargetRef.Of(permanent.Id)));
                return false;
            }
        return true;
    }

    /// <summary>Whether the ability resolving now is a permanent's modular: what puts its +1/+1 counters on an artifact creature as it dies.</summary>
    internal bool ModularResolving() =>
        State.Stack.LastOrDefault(x => x.Id == _resolvingItem) is { Kind: StackKind.Triggered, Effects: [Optional { Effect: PutCounters { Counters.Count: CountersItHad } }] };

    /// <summary>
    /// How many cards from the top of a library <paramref name="player"/> searches when they search one: "if an opponent would
    /// search a library, that player searches the top four cards of that library instead" (the fewest any such permanent
    /// allows); null for the whole library.
    /// </summary>
    public int? SearchDepth(PlayerId player)
    {
        int? depth = null;
        foreach (var (replacement, would, holder) in Standing<SearchLibrary>().ToList())
            if (Unwrapped(replacement.Instead) is SearchLibrary { Wanted: [ObjectSelector { Count: var top }] }
                && Resolver.Players(State, would.Subject, holder.Controller, holder.Id).Contains(player)
                && Quantities.Evaluate(top, StandingContext(holder, 0, TargetRef.Of(player))) is { } cards)
                depth = Math.Max(0, Math.Min(depth ?? int.MaxValue, cards));
        return depth;
    }

    /// <summary>The life <paramref name="player"/> loses once the standing replacements have applied ("they lose twice that much life instead").</summary>
    int LifeLossInstead(PlayerId player, int amount)
    {
        foreach (var (replacement, would, holder) in Standing<LoseLife>().ToList())
        {
            var whose = would.Subject as PlayerSelector ?? ((LoseLife)would.What).Player as PlayerSelector ?? new PlayerSelector(PlayerKind.You);
            if (!Resolver.Players(State, whose, holder.Controller, holder.Id).Contains(player) || Unwrapped(replacement.Instead) is not LoseLife lose)
                continue;
            amount = Math.Max(0, Quantities.Evaluate(lose.Amount, StandingContext(holder, amount, TargetRef.Of(player))) ?? amount);
        }
        return amount;
    }

    /// <summary>The cards <paramref name="player"/> mills once the standing replacements have applied ("they mill that many cards plus four instead").</summary>
    public int MillInstead(PlayerId player, int count)
    {
        if (count <= 0)
            return count;
        foreach (var (replacement, would, holder) in Standing<Mill>().ToList())
        {
            var whose = would.Subject as PlayerSelector ?? ((Mill)would.What).Player as PlayerSelector ?? new PlayerSelector(PlayerKind.You);
            if (!Resolver.Players(State, whose, holder.Controller, holder.Id).Contains(player) || Unwrapped(replacement.Instead) is not Mill mill)
                continue;
            count = Math.Max(0, Quantities.Evaluate(mill.Count, StandingContext(holder, count, TargetRef.Of(player))) ?? count);
        }
        return count;
    }

    EffectContext StandingContext(GameObject holder, int amount, TargetRef about) =>
        new(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), LastAmount: amount, Last: [about]);

    /// <summary>A replacement that adds comes before one that multiplies: whoever is affected orders them, and that order gives the most.</summary>
    static int Multiplies(Quantity amount) => amount is Product or Adjusted { Factor: not null } ? 1 : 0;

    bool _replacingLife;

    /// <summary>
    /// The life <paramref name="player"/> gains once the standing replacements have applied: more ("twice that much",
    /// "that much plus 1"), none ("gains no life instead"), or none with something else done instead ("draw that many
    /// cards instead", "that player loses that much life instead").
    /// </summary>
    int LifeGainInstead(PlayerId player, int amount, string reason)
    {
        if (_replacingLife)
            return amount;
        var standing = Standing<GainLife>()
            .Where(x => Resolver.Players(State, x.Would.Subject as PlayerSelector ?? ((GainLife)x.Would.What).Player as PlayerSelector ?? new PlayerSelector(PlayerKind.You), x.Holder.Controller, x.Holder.Id).Contains(player))
            // "If a spell or ability would cause its controller to gain life": not what lifelink gains, nor what another player's spell gives.
            .Where(x => ((GainLife)x.Would.What).Player is not Reference || reason != "lifelink"
                && (State.Stack.FirstOrDefault(i => i.Id == _resolvingItem) is not { } causing || causing.Controller == player))
            .OrderBy(x => Unwrapped(x.Replacement.Instead) is GainLife gain ? Multiplies(gain.Amount) : 2)
            .ToList();
        foreach (var (replacement, _, holder) in standing)
        {
            var ctx = StandingContext(holder, amount, TargetRef.Of(player));
            switch (Unwrapped(replacement.Instead))
            {
                case GainLife gain:
                    amount = Math.Max(0, Quantities.Evaluate(gain.Amount, ctx) ?? amount);
                    if (amount == 0)
                        return 0;
                    break;
                case LoseLife lose:
                    ChangeLife(player, -(Quantities.Evaluate(lose.Amount, ctx) ?? amount), "lose", ctx.Source);
                    return 0;
                case var other:
                    _replacingLife = true;
                    try { Interpreter.Execute(other, ctx); }
                    finally { _replacingLife = false; }
                    return 0;
            }
        }
        return amount;
    }

    /// <summary>How many standing rules have <paramref name="flipper"/> flip two coins for one and ignore one of them: each doubles the coins flipped.</summary>
    public int CoinsIgnored(PlayerId flipper) =>
        Standing<FlipCoin>().Count(x => Unwrapped(x.Replacement.Instead) is FlipCoin { Ignored: > 0 }
            && Resolver.Players(State, x.Would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), x.Holder.Controller, x.Holder.Id).Contains(flipper));

    /// <summary>Whether a standing rule has damage dealt to <paramref name="target"/> as though its source had <paramref name="keyword"/> ("all damage is dealt as though its source had wither").</summary>
    bool DealtAsThough(string keyword, TargetRef target) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is DamageDealtAsThough rule && rule.Keyword == keyword
            && (rule.To is null || target.IsPlayer && rule.To is PlayerSelector to && Resolver.Players(State, to, x.Source.Controller, x.Source.Id).Contains(target.Player.Value)));

    /// <summary>Whether a standing rule keeps <paramref name="permanent"/> from being turned face up ("permanents your opponents control can't be turned face up during your turn").</summary>
    /// <remarks>(Nor is a manifested or cloaked instant or sorcery ever: it's revealed and stays face down, 701.40g.)</remarks>
    bool CantBeTurnedFaceUp(GameObject permanent) =>
        permanent.Card.IsInstant || permanent.Card.Types.Contains("Sorcery") || Characteristics.ActiveStatics(State).Any(x => x.Effect is CantBeTurnedFaceUp cant && Characteristics.Covers(State, cant.Objects, x.Source, permanent));

    /// <summary>Whether a standing rule keeps <paramref name="permanent"/> from transforming ("non-Human Werewolves you control can't transform").</summary>
    bool CantTransform(GameObject permanent) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is CantTransform cant && Characteristics.Covers(State, cant.Objects, x.Source, permanent));

    /// <summary>How many more dice <paramref name="roller"/> rolls than a roll asks for, the lowest of them ignored: one for each standing rule that says so.</summary>
    public int DiceIgnored(PlayerId roller) =>
        Standing<RollDice>().Where(x => Unwrapped(x.Replacement.Instead) is RollDice { IgnoreLowest: > 0 }
                && Resolver.Players(State, x.Would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), x.Holder.Controller, x.Holder.Id).Contains(roller))
            .Sum(x => ((RollDice)Unwrapped(x.Replacement.Instead)).IgnoreLowest);

    /// <summary>Whether a standing rule keeps counters of <paramref name="kind"/> from being put on <paramref name="permanent"/>.</summary>
    bool CantHaveCounters(GameObject permanent, string kind) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is CantHaveCounters cant
            && (cant.Kind is null || string.Equals(cant.Kind, kind, StringComparison.OrdinalIgnoreCase))
            && (cant.Objects is null or Self ? x.Source.Id == permanent.Id : Characteristics.Covers(State, cant.Objects, x.Source, permanent)));

    /// <summary>Whether a standing rule keeps <paramref name="card"/>, where it is, from entering the battlefield ("creature cards in graveyards and libraries can't enter the battlefield").</summary>
    /// <remarks>"Lands can't enter the battlefield" (Worms of the Earth) says nothing of where from: judged as the permanent the card would be.</remarks>
    bool CantEnter(GameObject card) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is CantEnterBattlefield { Objects: ObjectSelector barred }
            && Filters.Matches(State, barred.Filter, barred.Filter?.Zone is null ? card with { Zone = Zone.Battlefield } : card, x.Source.Controller, x.Source.Id));

    /// <summary>
    /// What a player keeps of their unspent mana as a step or phase ends: the colors a rule says they don't lose ("you
    /// don't lose unspent green mana", "players don't lose unspent mana"), or all of it as one kind ("that mana becomes
    /// colorless instead"). Null when it's all lost.
    /// </summary>
    (ManaPool Pool, ImmutableList<RestrictedMana> Restricted)? UnspentKept(PlayerState player)
    {
        // "If you would lose unspent mana, that mana becomes colorless instead": every kind of it, restricted or not.
        if (Standing<LoseUnspentMana>().FirstOrDefault(x => Resolver.Players(State, x.Would.Subject ?? new PlayerSelector(PlayerKind.You), x.Holder.Controller, x.Holder.Id).Contains(player.Id)) is { Replacement: { } becoming }
            && Unwrapped(becoming.Instead) is ManaBecomes { Color: var into })
        {
            var color = Colors.OfName(into);
            var total = player.Pool.Total;
            return (color is { } one ? ManaPool.Empty.Add(one, total) : ManaPool.Empty.AddColorless(total),
                player.RestrictedList.Select(x => x with { Color = color }).ToImmutableList());
        }
        var all = false;
        HashSet<Color?> kept = [];
        var statics = Characteristics.ActiveStatics(State).Select(x => (x.Effect, Controller: x.Source.Controller, Source: x.Source.Id))
            .Concat(State.Temporary.Where(x => x.Standing && x.Abilities is { Count: > 0 } && x.ActiveIn(State) && (State.Object(x.Target) ?? State.LastKnownOf(x.Target)) is not null)
                .SelectMany(x => x.Abilities.OfType<StaticAbility>().Select(a => (a.Effect, Controller: x.WhileController ?? (State.Object(x.Target) ?? State.LastKnownOf(x.Target)).Controller, Source: x.Target))));
        foreach (var (effect, controller, source) in statics)
        {
            if (effect is not KeepUnspentMana keeps || !Resolver.Players(State, keeps.Player ?? new PlayerSelector(PlayerKind.You), controller, source).Contains(player.Id))
                continue;
            if (keeps.Color is null)
                all = true;
            else
                kept.Add(Colors.OfName(keeps.Color));
        }
        if (all)
            return (player.Pool, player.RestrictedList);
        if (kept.Count == 0)
            return null;
        var pool = ManaPool.Empty;
        foreach (var color in kept)
            pool = color is { } one ? pool.Add(one, player.Pool.Of(one)) : pool.AddColorless(player.Pool.Colorless);
        return (pool, player.RestrictedList.Where(x => kept.Contains(x.Color)).ToImmutableList());
    }

    /// <summary>Counter kinds the engine keeps as marks of its own; no card puts them, so nothing replaces them.</summary>
    public static bool IsMarkerCounter(string kind) => kind is "class-level" or "monstrous" or "renowned" or "regeneration-shield" or "deathtouch-damage" or "echo-paid" or DamageRemovalShield;

    /// <summary>
    /// Counters about to be put on a permanent or given to a player, after the standing replacements: the event with
    /// its amount changed, or null when none are put after all.
    /// </summary>
    GameEvent CountersInstead(GameEvent evt)
    {
        var (kind, amount) = evt switch
        {
            CountersChanged put => (put.Kind, put.Delta),
            PoisonChanged poison => ("poison", poison.Delta),
            EnergyChanged energy => ("energy", energy.Delta),
            PlayerCountersChanged other => (other.Kind, other.Delta),
            _ => (null, 0),
        };
        var onPlayer = evt switch { PoisonChanged poison => poison.Player, EnergyChanged energy => energy.Player, PlayerCountersChanged other => other.Player, _ => (PlayerId?)null };
        if (kind is null || IsMarkerCounter(kind))
            return evt;
        // "You can't get poison counters", "players can't get counters".
        if (onPlayer is { } getter && (Barred(getter, "GetCounters") || evt is PoisonChanged && Barred(getter, "GetPoisonCounters")))
            return null;
        var onObject = evt is CountersChanged { Object: var id } ? State.Object(id) : null;
        if (evt is CountersChanged && onObject is not { Zone: Zone.Battlefield })
            return evt;
        // "This creature can't have counters put on it", "creatures you control can't have -1/-1 counters put on them."
        if (onObject is not null && CantHaveCounters(onObject, kind))
            return null;
        var before = amount;
        var applicable = new List<(Replacement Replacement, WouldHappen Would, GameObject Holder)>();
        foreach (var (replacement, would, holder) in Standing<PutCounters>().OrderBy(x => Multiplies(PutInstead(x.Replacement.Instead).Put.Counters.Count)).ToList())
        {
            var what = (PutCounters)would.What;
            if (what.Counters.Kind is { } named && !string.Equals(named, kind, StringComparison.OrdinalIgnoreCase))
                continue;
            // "If an effect would put one or more counters …": not counters put as a cost (a loyalty ability's +1, "put a -1/-1
            // counter on this creature: …"). A planeswalker entering with its loyalty is given them by an effect, its own ability.
            if (PayingCosts && ByAnEffect(would))
                continue;
            // "If a modular triggered ability would put …" (Zabaz).
            if (would.While is FromModular && !ModularResolving())
                continue;
            var on = CountersGoOn(would, what);
            // "On a permanent or player": either.
            var covered = onPlayer is { } getting
                ? (on is Union both ? both.Members.OfType<PlayerSelector>() : on is PlayerSelector one ? [one] : []).Any(x => Resolver.Players(State, x, holder.Controller, holder.Id).Contains(getting))
                : on is Union either ? either.Members.Any(x => x is not PlayerSelector && Characteristics.Covers(State, x, holder, onObject)) : on is not PlayerSelector && Characteristics.Covers(State, on, holder, onObject);
            if (!covered)
                continue;
            // "If you would put one or more counters on a permanent", "if an opponent would put …": by whom. Whoever carries
            // out the effect puts them; with no effect under way, the controller of what they go on.
            if (would.Subject is PlayerSelector by && what.Objects is ObjectSelector or Union)
            {
                var placer = CounterPlacer ?? onObject?.Controller ?? onPlayer ?? holder.Controller;
                if (!Resolver.Players(State, by, holder.Controller, holder.Id).Contains(placer))
                    continue;
            }
            applicable.Add((replacement, would, holder));
        }
        // 616.1: whoever is affected (the controller of the permanent, the player getting them) chooses the order the
        // replacements apply in, one at a time; offered with those that add before those that multiply, which gives the most.
        var affected = onObject?.Controller ?? onPlayer;
        while (applicable.Count > 0)
        {
            var next = 0;
            if (applicable.Count > 1 && affected is { } orderer)
                next = Math.Clamp(Decide(new ChooseOne(orderer, $"Apply which replacement to the {kind} counters first?", applicable.Select(x => x.Holder.Card.Name).ToImmutableList())).Index, 0, applicable.Count - 1);
            var (replacement, _, holder) = applicable[next];
            applicable.RemoveAt(next);
            var subject = onObject is not null ? TargetRef.Of(onObject.Id) : TargetRef.Of(holder.Controller);
            var (instead, then) = PutInstead(replacement.Instead);
            var ctx = StandingContext(holder, amount, subject);
            amount = Quantities.Evaluate(instead.Counters.Count, ctx) ?? amount;
            foreach (var step in then)
                ctx = Interpreter.Execute(step, ctx);
            if (amount <= 0)
                return null;
        }
        if (amount == before)
            return evt;
        return evt switch
        {
            CountersChanged put => put with { Delta = amount },
            PoisonChanged poison => poison with { Delta = amount },
            EnergyChanged energy => energy with { Delta = amount },
            PlayerCountersChanged other => other with { Delta = amount },
            _ => evt,
        };
    }

    /// <summary>The player carrying out the effect under way, who is the one putting any counters it puts.</summary>
    public PlayerId? CounterPlacer { get; set; }

    bool _multiplyingTokens;
    bool _addingTokens;
    int _tokenBatches;
    List<(ObjectId Token, CardDefinition WouldBe)> _batchTokens;

    /// <summary>
    /// What each standing substitution chose for the token event under way, by the permanent stating it: the option taken,
    /// or -1 for none. One event's tokens are all replaced alike ("you may instead create that many 2/2 green cat creature
    /// tokens … or that many 3/1 green dog creature tokens …" is chosen once for them), and "the first time you would
    /// create one or more tokens each turn" is asked once, as the event begins.
    /// </summary>
    Dictionary<(ObjectId Holder, Replacement Replacement), int> _tokenChoices;

    /// <summary>One effect's tokens are created as one event: "those tokens plus a 1/1 white soldier creature token" adds one soldier to them, however many they are.</summary>
    public void BeginTokenBatch()
    {
        if (_tokenBatches++ == 0)
        {
            _batchTokens = [];
            // (The tokens a replacement adds to the event are part of it, and replaced as it is.)
            if (!_addingTokens)
            {
                _tokenChoices = null;
                AddedTokens = [];
            }
        }
    }

    public void EndTokenBatch()
    {
        if (--_tokenBatches > 0)
            return;
        var created = _batchTokens;
        _batchTokens = null;
        if (created is { Count: > 0 })
            AddToTokens(created);
        if (!_addingTokens)
            _tokenChoices = null;
    }

    /// <summary>The further tokens replacements added to the last event ("those tokens plus a 1/1 green frog creature token are created instead"): what its effect says of the tokens is said of these as well.</summary>
    internal ImmutableList<TargetRef> AddedTokens { get; private set; } = [];

    /// <summary>A token was created: one of an effect's batch, with the token the effect asked for in its place (<paramref name="wouldBe"/>).</summary>
    void TokenCreated(ObjectId token, CardDefinition wouldBe)
    {
        if (_addingTokens || _multiplyingTokens)
            return;
        if (_batchTokens is not null)
            _batchTokens.Add((token, wouldBe));
        else
            AddToTokens([(token, wouldBe)]);
    }

    /// <summary>
    /// "If one or more tokens would be created under your control, those tokens plus a clue token are created instead": the
    /// further token, once for the event. It applies where the tokens the event would create are of the kind it names, or
    /// those a substitution made instead are: the affected player orders the replacements, and that order gives the most.
    /// </summary>
    void AddToTokens(IReadOnlyList<(ObjectId Token, CardDefinition WouldBe)> created)
    {
        // The tokens one permanent's replacement adds are among those the next one's sees (two Academy Manufactors make nine of
        // one clue); its own replacements see the event as it came to it.
        var made = created.ToList();
        ObjectId? adding = null;
        foreach (var (replacement, would, holder) in Standing<CreateTokens>().ToList())
        {
            if (adding != holder.Id)
                (adding, created) = (holder.Id, made.ToList());
            // ("If you would create a food token, instead create a food token and a treasure token": the further token for each food
            // token made, the first step naming the token again.)
            var predefined = ((CreateTokens)would.What).Token is TokenSpec { Predefined: { } named } ? named : null;
            var eachToken = predefined is not null && Unwrapped(replacement.Instead) is Sequence { Steps: [CreateTokens { Token: TokenSpec { Predefined: var again } }, CreateTokens { Token: TokenSpec }, ..] }
                && again == predefined;
            if (Unwrapped(replacement.Instead) is not Sequence { Steps: [CreateTokens { Token: ThoseTokens or TokenSpec }, CreateTokens { Token: TokenSpec }, ..] added }
                || added.Skip(1).Any(x => x is not CreateTokens { Token: TokenSpec }) || added.Count > 2 && !eachToken
                || Unwrapped(replacement.Instead) is Sequence { Steps: [CreateTokens { Token: TokenSpec }, ..] } && !eachToken)
                continue;
            var players = Resolver.Players(State, would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), holder.Controller, holder.Id);
            var types = ((CreateTokens)would.What).Token is TokenSpec { Types: { Count: > 0 } wanted } ? wanted : null;
            // "One or more treasure tokens": the kind of token, by its subtype.
            var subtypes = ((CreateTokens)would.What).Token is TokenSpec { Subtypes: { Count: > 0 } kinds } ? kinds : predefined is not null ? [predefined] : null;
            bool Named(CardDefinition card) => card is not null && (types is null || types.All(card.Types.Contains)) && (subtypes is null || subtypes.All(card.Subtypes.Contains));
            var matching = created.Select(x => (Made: State.Object(x.Token), x.WouldBe)).Where(x => x.Made is not null && players.Contains(x.Made.Controller) && (Named(x.Made.Card) || Named(x.WouldBe))).ToList();
            var controllers = eachToken ? matching.Select(x => x.Made.Controller).ToList() : matching.Select(x => x.Made.Controller).Distinct().ToList();
            foreach (var controller in controllers)
            {
                _addingTokens = true;
                try
                {
                    var next = State.NextObjectId;
                    var beside = matching.Where(x => x.Made.Controller == controller).ToList();
                    foreach (var step in added.Skip(1).Cast<CreateTokens>())
                    {
                        // "A 3/3 ooze creature token that's tapped and attacking": the further one is as well (a creature, where it attacks).
                        var further = (TokenSpec)step.Token;
                        var extra = step with { Token = further with
                        {
                            Tapped = further.Tapped || beside.All(x => x.Made.Tapped),
                            Attacking = further.Attacking || further.Types?.Contains("Creature") == true && beside.All(x => x.Made.Attacking),
                        } };
                        // ("Those tokens plus that many 1/1 green Squirrel creature tokens", Chatterfang: as many as there were.)
                        Interpreter.Execute(extra, StandingContext(holder, eachToken ? 1 : matching.Count(x => x.Made.Controller == controller), TargetRef.Of(controller)) with { Controller = controller });
                    }
                    for (var id = next; id < State.NextObjectId; id++)
                        if (State.Object(new ObjectId(id)) is { IsToken: true } token)
                        {
                            made.Add((token.Id, token.Card));
                            AddedTokens = AddedTokens.Add(TargetRef.Of(token.Id));
                        }
                }
                finally
                {
                    _addingTokens = false;
                }
            }
        }
    }

    /// <summary>
    /// The tokens a replacement creates in place of those an event would, and whether the affected player may decline it:
    /// "that many 4/4 white angel creature tokens with flying and vigilance are created instead", "you may instead create
    /// that many 2/2 green cat creature tokens with haste or that many 3/1 green dog creature tokens with vigilance", "you
    /// may instead create that many tokens that are copies of enchanted permanent". Null for any other replacement.
    /// </summary>
    static (bool May, IReadOnlyList<Token> Options)? TokenSubstitutes(Effect instead)
    {
        var may = false;
        instead = Unwrapped(instead);
        if (instead is Optional { Chooser: null or PlayerSelector { Kind: PlayerKind.You } } optional)
        {
            may = true;
            instead = Unwrapped(optional.Effect);
        }
        List<Effect> options = instead is ChoiceOf { Options.Count: > 0 } choice ? choice.Options.Select(Unwrapped).ToList() : [instead];
        if (!options.All(x => x is CreateTokens { Token: TokenSpec or TokenCopy { Stats: null, Exceptions: null, Tapped: false, Attacking: false }, Count: Special { Kind: "ThatMany" }, Player: null, PerEach: null }))
            return null;
        return (may, options.Select(x => ((CreateTokens)x).Token).ToList());
    }

    /// <summary>"Each token that would be created under an opponent's control this turn is created under your control instead": whose control the tokens are created under.</summary>
    PlayerId TokenControllerInstead(PlayerId controller)
    {
        foreach (var (replacement, would, holder) in Standing<CreateTokens>().ToList())
            if (Unwrapped(replacement.Instead) is CreateTokens { Token: ThoseTokens, Count: null, Player: PlayerSelector to } && would.Subject is PlayerSelector from
                && Resolver.Players(State, from, holder.Controller, holder.Id).Contains(controller)
                && Resolver.Players(State, to, holder.Controller, holder.Id) is { Count: > 0 } under)
                controller = under[0];
        return controller;
    }

    /// <summary>
    /// The token made in place of <paramref name="token"/> by a standing substitution: a <see cref="TokenSpec"/> to create,
    /// a <see cref="CardDefinition"/> to create a copy of ("that many tokens that are copies of enchanted permanent"), or
    /// null for the token itself.
    /// </summary>
    object TokenSubstitute(PlayerId controller, CardDefinition token)
    {
        // (What a substitution makes is itself a token that would be created: a Fish made a Shark is made an Octopus, each rule once.)
        object made = null;
        HashSet<(ObjectId, Replacement)> applied = [];
        while (TokenSubstituteOnce(controller, made is TokenSpec instead ? CardDefinition.FromToken(instead) : token, applied) is { } next)
        {
            made = next;
            if (made is not TokenSpec)
                break;
        }
        return made;
    }

    object TokenSubstituteOnce(PlayerId controller, CardDefinition token, HashSet<(ObjectId Holder, Replacement Rule)> applied)
    {
        foreach (var (replacement, would, holder) in Standing<CreateTokens>().ToList())
        {
            if (TokenSubstitutes(replacement.Instead) is not { } substitutes || applied.Contains((holder.Id, replacement)))
                continue;
            if (!Resolver.Players(State, would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), holder.Controller, holder.Id).Contains(controller))
                continue;
            if (((CreateTokens)would.What).Token is TokenSpec { Types: { Count: > 0 } types } && !types.All(token.Types.Contains))
                continue;
            if (((CreateTokens)would.What).Token is TokenSpec { Subtypes: { Count: > 0 } subtypes } && !subtypes.All(token.Subtypes.Contains))
                continue;
            _tokenChoices ??= [];
            var key = (holder.Id, replacement);
            if (!_tokenChoices.TryGetValue(key, out var chosen))
                _tokenChoices[key] = chosen = ChooseSubstitute(replacement, would, holder, substitutes);
            if (chosen >= 0 && chosen < substitutes.Options.Count && SubstituteMade(substitutes.Options[chosen], holder) is { } made)
            {
                applied.Add((holder.Id, replacement));
                return made;
            }
        }
        return null;
    }

    /// <summary>What a substitution's option makes: the token described, or what is copied ("copies of equipped creature"); null with nothing to copy.</summary>
    object SubstituteMade(Token option, GameObject holder) =>
        option switch
        {
            TokenSpec spec => spec,
            TokenCopy { Of: Self } => holder.Card,
            // "Choose a creature other than Esix and create that many tokens that are copies of that creature": the one chosen.
            TokenCopy { Of: ObjectSelector { Quantifier: Quantifier.Any } } when _tokenCopied is { } picked && picked.Holder == holder.Id && State.Object(picked.Copied) is { Zone: Zone.Battlefield } chosen => chosen.Card,
            TokenCopy copy => Resolver.Objects(copy.Of, StandingContext(holder, 1, TargetRef.Of(holder.Controller))).Select(State.Object).FirstOrDefault(x => x is { Zone: Zone.Battlefield })?.Card,
            _ => null,
        };

    /// <summary>
    /// Whether a substitution applies to the token event beginning now, and which of its options: none where its condition
    /// doesn't hold ("the first time you would create one or more tokens each turn"), or nothing it could copy is there;
    /// otherwise as its controller chooses where it says "you may" or offers more than one.
    /// </summary>
    int ChooseSubstitute(Replacement replacement, WouldHappen would, GameObject holder, (bool May, IReadOnlyList<Token> Options) substitutes)
    {
        if (would.While is { } held && Conditions.Evaluate(held, EffectContext.Snapshot(State, holder.Controller, holder.Id)) != true)
            return -1;
        var available = Enumerable.Range(0, substitutes.Options.Count).Where(i => SubstituteMade(substitutes.Options[i], holder) is not null).ToList();
        if (available.Count == 0)
            return -1;
        var described = available.Select(i => Interpreter.Describe(new CreateTokens(substitutes.Options[i], new Special("ThatMany")))).ToImmutableList();
        if (substitutes.May && !Decide(new YesNo(holder.Controller, $"{holder.Card.Name}: instead {string.Join(" or ", described)}?")).Yes)
            return -1;
        if (available.Count == 1)
        {
            ChooseCopied(substitutes.Options[available[0]], holder);
            return available[0];
        }
        var pick = Decide(new ChooseOne(holder.Controller, $"{holder.Card.Name}: create instead", described));
        return available[Math.Clamp(pick.Index, 0, available.Count - 1)];
    }

    (ObjectId Holder, ObjectId Copied)? _tokenCopied;

    /// <summary>"Choose a creature other than Esix": which one the tokens made instead are copies of, where the option leaves a choice.</summary>
    void ChooseCopied(Token option, GameObject holder)
    {
        _tokenCopied = null;
        if (option is not TokenCopy { Of: ObjectSelector { Quantifier: Quantifier.Any } any })
            return;
        var offered = Resolver.Objects(any with { Quantifier = Quantifier.All }, StandingContext(holder, 1, TargetRef.Of(holder.Controller))).Where(x => x != holder.Id && State.Object(x) is { Zone: Zone.Battlefield }).Select(TargetRef.Of).ToImmutableList();
        if (offered.Count > 0)
            _tokenCopied = (holder.Id, (offered.Count == 1 ? offered[0] : Decide(new ChooseTargets(holder.Controller, $"{holder.Card.Name}: copies of which creature?", offered, 1, 1)).FirstOffered(offered, offered[0])).Object.Value);
    }

    /// <summary>The tokens the last <see cref="CreateToken"/> or <see cref="CreateCopyToken"/> made beyond the one it returned ("twice that many of those tokens are created instead").</summary>
    public ImmutableList<ObjectId> ExtraTokens { get; private set; } = [];

    /// <summary>
    /// How many of <paramref name="token"/> are created for each one an effect would create under <paramref name="controller"/>'s
    /// control. A multiplier naming a kind of token applies where the token the event would create (<paramref name="wouldBe"/>)
    /// is of that kind, or the one a substitution made instead is: the affected player orders them, and that order gives the most.
    /// </summary>
    int TokensInstead(PlayerId controller, CardDefinition token, CardDefinition wouldBe)
    {
        var each = 1;
        foreach (var (replacement, would, holder) in Standing<CreateTokens>())
        {
            if (Unwrapped(replacement.Instead) is not CreateTokens { Token: ThoseTokens, Count: not null })
                continue;
            if (!Resolver.Players(State, would.Subject as PlayerSelector ?? new PlayerSelector(PlayerKind.You), holder.Controller, holder.Id).Contains(controller))
                continue;
            // "If one or more creature tokens would be created": only tokens of that type.
            if (((CreateTokens)would.What).Token is TokenSpec { Types: { Count: > 0 } types } && !types.All(token.Types.Contains) && !types.All(wouldBe.Types.Contains))
                continue;
            each = Math.Max(each, Quantities.Evaluate(((CreateTokens)Unwrapped(replacement.Instead)).Count, StandingContext(holder, each, TargetRef.Of(controller))) ?? each);
        }
        return each;
    }

    /// <summary>Makes the further tokens a standing replacement calls for after <paramref name="first"/> was created in place of <paramref name="wouldBe"/>, each by <paramref name="another"/>.</summary>
    void CreateExtraTokens(ObjectId first, PlayerId controller, CardDefinition wouldBe, Func<ObjectId> another)
    {
        if (_multiplyingTokens)
            return;
        ExtraTokens = [];
        if (State.Object(first) is not { } made)
            return;
        var each = TokensInstead(controller, made.Card, wouldBe);
        if (each <= 1)
            return;
        _multiplyingTokens = true;
        try
        {
            var extra = ImmutableList.CreateBuilder<ObjectId>();
            for (var i = 1; i < each; i++)
                extra.Add(another());
            ExtraTokens = extra.ToImmutable();
        }
        finally
        {
            _multiplyingTokens = false;
        }
    }

    /// <summary>
    /// What a permanent asks for in place of entering: the first step of "if this land would enter, sacrifice a forest
    /// instead. If you do, put this land onto the battlefield. If you don't, put it into its owner's graveyard."
    /// </summary>
    public static Effect EntryPrice(Effect effect) =>
        effect is Replacement
        {
            Duration: null,
            NextTime: false,
            Would: WouldHappen { Subject: null or Self, What: EntersBattlefield { Objects: null or Self, If: null }, While: null },
            Instead: Sequence
            {
                Steps:
                [
                    var price,
                    Conditional { If: OutcomeCondition { Result: "Did" }, Then: ChangeZone { Objects: Self, To.Zone: nameof(Zone.Battlefield) }, Else: null },
                    Conditional { If: OutcomeCondition { Result: "DidNot" }, Then: ChangeZone { Objects: Self or Reference, To.Zone: nameof(Zone.Graveyard) }, Else: null },
                ],
            },
        } && price is Instead { Effect: MTGRulesIR.Model.Sacrifice or MTGRulesIR.Model.Discard or Exile { Objects: ObjectSelector { Filter.Zone.Zone: nameof(Zone.Graveyard) } } }
            or Optional { Effect: Instead { Effect: MTGRulesIR.Model.Sacrifice or MTGRulesIR.Model.Discard } }
            ? price
            : null;

    /// <summary>
    /// Whether <paramref name="obj"/> enters once its entry price was asked of <paramref name="player"/>: true with none
    /// to pay or when it was paid, false when it wasn't and the card goes to its owner's graveyard instead.
    /// </summary>
    bool PaysEntryPrice(GameObject obj, PlayerId player)
    {
        if (obj.Card.Abilities.OfType<ReplacementAbility>().Select(x => EntryPrice(x.Effect)).FirstOrDefault(x => x is not null) is not { } price)
            return true;
        // (X as it was cast: "exile x creature cards from your graveyard".)
        var ctx = new EffectContext(this, player, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), obj.Zone == Zone.Stack ? obj.XPaid : 0);
        if (price is Optional)
        {
            Interpreter.Execute(price, ctx);
            return LastOptionalTaken;
        }
        var paying = Unwrapped(price);
        // "Sacrifice two untapped lands": both or neither.
        if (paying is MTGRulesIR.Model.Sacrifice { Objects: ObjectSelector wanted })
        {
            var needed = wanted.Quantifier == Quantifier.Count ? Quantities.Evaluate(wanted.Count, ctx) ?? 1 : 1;
            if (State.Battlefield.Count(x => x.Controller == player && Filters.Matches(State, wanted.Filter, x, player, obj.Id)) < needed)
                return false;
            return (Interpreter.Execute(paying, ctx).Affected?.Count ?? 0) >= needed;
        }
        // "As this creature enters, exile x creature cards from your graveyard. If you can't, put this creature into its owner's
        // graveyard instead": all of them or none.
        if (paying is Exile { Objects: ObjectSelector exiling })
        {
            var needed = exiling.Quantifier == Quantifier.Count ? Quantities.Evaluate(exiling.Count, ctx) ?? 1 : 1;
            if (Resolver.Candidates(exiling.Filter, ctx).Count(x => Filters.Matches(State, exiling.Filter, x, player, obj.Id, ctx: ctx)) < needed)
                return false;
            return needed == 0 || (Interpreter.Execute(paying, ctx).Affected?.Count ?? 0) >= needed;
        }
        var before = Log.Count;
        Interpreter.Execute(paying, ctx);
        return Log.Count > before;
    }

    /// <summary>
    /// "Play with the top card of your library revealed", "players play with their hands revealed": the cards those
    /// rules show are known to every player for as long as they are where the rule shows them.
    /// </summary>
    void RevealStandingCards()
    {
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
        {
            // "You may look at the top card of your library any time", "… at face-down creatures your opponents control any time": what
            // it names is known to its controller. "Equipped creature has 'you may look …'": to the controller of what has it.
            if (effect is LookAt { AnyTime: true } looking)
                ShowTo(source.Controller, looking.What, source);
            else if (effect is GrantAbility { Objects: { } having, Ability: EffectLine { Effect: Optional { Effect: LookAt { AnyTime: true } given } } })
                foreach (var holder in Resolver.Objects(having, EffectContext.Snapshot(State, source.Controller, source.Id)).Select(State.Object).Where(x => x is not null).ToList())
                    ShowTo(holder.Controller, given.What, holder);
            if (effect is not (PlayWithTopCardRevealed or PlayWithHandRevealed))
                continue;
            var selector = (effect is PlayWithTopCardRevealed top ? top.Player : ((PlayWithHandRevealed)effect).Player) as PlayerSelector ?? new PlayerSelector(PlayerKind.You);
            foreach (var player in Resolver.Players(State, selector, source.Controller, source.Id))
            {
                var shown = effect is PlayWithTopCardRevealed
                    ? State.Player(player).Library.Take(1)
                    : State.Player(player).Hand;
                Show(shown);
            }
        }
        foreach (var held in State.LifeGainBanList.Where(x => x.Action == HidingTheirHand && (x.WhileOn is not { } on || State.Object(on) is { Zone: Zone.Battlefield } there && there.ZoneChangeCount == x.WhileOnZoneChanges)).ToList())
            foreach (var player in held.Players)
                Show(State.Player(player).Hand);

        void Show(IEnumerable<ObjectId> shown)
        {
            var unseen = shown.Where(id => State.Object(id) is { } card && State.PlayerIds.Any(viewer => !card.IsKnownTo(viewer))).ToImmutableList();
            if (unseen.Count > 0)
                Emit(new Revealed(unseen));
        }
    }

    /// <summary>What a standing "you may look at … any time" of <paramref name="source"/>'s names, shown to its player alone where they haven't seen it.</summary>
    void ShowTo(PlayerId viewer, Selector what, GameObject source)
    {
        foreach (var part in what is Union { Members: { } parts } ? parts : [what])
            if (Resolver.Objects(part, EffectContext.Snapshot(State, viewer, source.Id)).Where(id => State.Object(id) is { } card && (card.FaceDown || card.Zone is Zone.Hand or Zone.Library) && !card.IsKnownTo(viewer)).ToImmutableList() is { Count: > 0 } unseen)
                Emit(new Revealed(unseen, viewer, source.Id));
    }
}
