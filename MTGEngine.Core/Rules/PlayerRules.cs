namespace MTGEngine.Core;

/// <summary>
/// Things players can't do while a permanent says so, or for a turn once an effect has: "players can't draw cards",
/// "each opponent can't draw more than one card each turn", "players can't search libraries", "players can't cycle
/// cards", "players can't activate planeswalkers' loyalty abilities", "you can't get poison counters", "players can't
/// pay life or sacrifice creatures to cast spells or activate abilities". Each is read where the action happens.
/// </summary>
public sealed partial class Game
{
    /// <summary>The actions a "players can't …" names that the engine reads.</summary>
    public static readonly ImmutableHashSet<string> BarredActions =
    [
        "DrawCards", "DrawMoreThanOne", BecomingTheMonarch, "VentureMoreThanOne", "SearchLibraries", "SearchLibrariesUnlessPaidTwo", "CastSpellSharingColorWithLastSpellThisTurn", "BeAttackedUnlessActiveLastTurn", "PutLandWithoutSacrificingIfAtLeastAsManyLands", "CycleCards", "ActivateLoyaltyAbilities", "GetPoisonCounters", "GetCounters",
        "PayLifeOrSacrificeCreaturesAsCosts", "PayLifeOrSacrificeNonlandPermanentsAsCosts", "ChangeLifeTotal", "PayLifeAsCostsExceptManaAbilities",
        ChoosingTheirVotes, LosingLife, LosingLifeToDamage, BeMadeToSacrifice, BeMadeToDiscard, SearchOwnLibraryByOwnEffects, ActivatePowerUpAbilities, LosingLifeToRadiation, LosingUnspentMana, LosingStunCounters,
    ];

    /// <summary>"You choose how each player votes this turn": the one barred votes as the other player chooses.</summary>
    public const string ChoosingTheirVotes = "ChooseTheirVotes";

    /// <summary>Who picks how <paramref name="voter"/> votes.</summary>
    internal PlayerId VoteChooser(PlayerId voter) => Barred(voter, ChoosingTheirVotes) ? State.PlayersInGame.FirstOrDefault(p => p != voter, voter) : voter;

    /// <summary>"Play with their hand revealed for as long as this creature remains on the battlefield": what such a player can't do.</summary>
    public const string HidingTheirHand = "HideTheirHand";

    /// <summary>"You may play lands and cast spells from that player's hand this turn": what such a player can't do, <paramref name="by"/> playing from it.</summary>
    internal static string KeepingTheirHandFrom(PlayerId by) => $"KeepTheirHandFrom:{by.Value}";

    /// <summary>"Players can't lose life this turn": not to damage, an effect or a cost.</summary>
    public const string LosingLife = "LoseLife";

    /// <summary>"Damage doesn't cause you to lose life": it is dealt all the same.</summary>
    public const string LosingLifeToDamage = "LoseLifeToDamage";

    /// <summary>"A player losing unspent mana causes that player to lose that much life."</summary>
    public const string LosingUnspentMana = "LoseUnspentManaWithoutLosingLife";

    /// <summary>"Stun counters can't be removed from permanents your opponents control."</summary>
    public const string LosingStunCounters = "LoseStunCounters";

    /// <summary>"You gain life rather than lose life from radiation."</summary>
    public const string LosingLifeToRadiation = "LoseLifeFromRadiationButGainsIt";

    /// <summary>"During that turn, power-up abilities can't be activated."</summary>
    public const string ActivatePowerUpAbilities = "ActivatePowerUpAbilities";

    /// <summary>"Spells and abilities your opponents control can't cause you to sacrifice permanents": what another player's effect can't have this player do.</summary>
    public const string BeMadeToSacrifice = "BeMadeToSacrifice";

    /// <summary>"… can't cause you to discard cards."</summary>
    public const string BeMadeToDiscard = "BeMadeToDiscard";

    /// <summary>"Spells and abilities your opponents control can't cause their controller to search their library": a player's own effect, their own library.</summary>
    public const string SearchOwnLibraryByOwnEffects = "SearchOwnLibraryByOwnEffects";

    /// <summary>Whether <paramref name="player"/> can't do <paramref name="action"/> now: a permanent's standing rule, or one an effect set up that hasn't run out.</summary>
    /// <summary>"For as long as this creature remains on the battlefield", "until this leaves the battlefield": a lasting tied to its source staying.</summary>
    public static bool WhileThisRemains(Duration duration) =>
        duration is UntilThisLeaves or While { Condition: Did { Effect: Remains { Objects: Self, State: "OnTheBattlefield" } } };

    /// <summary>"You can't become the monarch this turn" (Jared Carthalion, True Heir).</summary>
    public const string BecomingTheMonarch = "BecomeTheMonarch";

    public bool Barred(PlayerId player, string action) => Barred(State, player, action);

    static bool Barred(GameState state, PlayerId player, string action)
    {
        if (state.LifeGainBanList.Any(x => x.Action == action && x.Players.Contains(player)
                && (x.WhileOn is not { } on || state.Object(on) is { Zone: Zone.Battlefield } there && there.ZoneChangeCount == x.WhileOnZoneChanges)))
            return true;
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            if (effect is PlayerCant { Duration: null } cant && cant.Action == action
                && Resolver.Players(state, cant.Player ?? new PlayerSelector(PlayerKind.EachPlayer), source.Controller, source.Id).Contains(player))
                return true;
        return false;
    }

    /// <summary>What a keyword a player has for a time is recorded under, beside the things players can't do for a time.</summary>
    public const string PlayerKeyword = "Keyword:";

    /// <summary>The players among what a keyword is given to: "you and this creature have hexproof" (Gruul Spellbreaker) gives it to you too.</summary>
    static IEnumerable<PlayerSelector> Named(Selector objects) => objects is Union { Members: { } members } ? members.OfType<PlayerSelector>() : objects is PlayerSelector one ? [one] : [];

    /// <summary>
    /// Whether <paramref name="player"/> has <paramref name="keyword"/>: "you have hexproof", "you have shroud" from a
    /// permanent's standing rule, or gained for a time ("you gain shroud until end of turn").
    /// </summary>
    public static bool PlayerHas(GameState state, PlayerId player, string keyword)
    {
        if (state.LifeGainBanList.Any(x => x.Action == PlayerKeyword + keyword && x.Players.Contains(player)))
            return true;
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            if (effect is Pump { Objects: PlayerSelector or Union, Remove: false, Keywords: { Count: > 0 } keywords } gives
                && keywords.Any(k => k.Parameter is null && CardDefinition.Normalize(k.Keyword) == keyword)
                && Named(gives.Objects).Any(who => (gives.Duration is not DuringPhase during || Characteristics.PhaseHolds(during.Phase, state, source)) && Resolver.Players(state, who, source.Controller, source.Id).Contains(player)))
                return true;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="player"/> has protection from <paramref name="source"/>: "you have protection from the
    /// chosen card name", "from each of your opponents" as a permanent's standing rule, or gained for a time ("you gain
    /// protection from the color of your choice until end of turn"). The player can't be targeted or dealt damage by it.
    /// </summary>
    public static bool PlayerProtectedFrom(GameState state, PlayerId player, GameObject source, bool asDamage = false)
    {
        if (source is null)
            return false;
        Characteristics theirs = null;
        bool Covers(string named, GameObject holder) =>
            named.StartsWith(Keywords.ProtectionFrom, StringComparison.Ordinal)
            && Keywords.QualityCovers(state, named[Keywords.ProtectionFrom.Length..], source, theirs ??= asDamage ? Characteristics.AsDamageSource(state, source) : Characteristics.Of(state, source), player, holder, null);
        foreach (var ban in state.LifeGainBanList)
            if (ban.Action is { } held && held.StartsWith(PlayerKeyword + Keywords.ProtectionFrom, StringComparison.Ordinal) && ban.Players.Contains(player) && Covers(held[PlayerKeyword.Length..], null))
                return true;
        foreach (var (effect, holder) in Characteristics.ActiveStatics(state))
            if (effect is Pump { Objects: PlayerSelector or Union, Remove: false, Keywords: { Count: > 0 } keywords } gives
                && keywords.Any(k => k.Parameter is not null && CardDefinition.Normalize(k.Keyword) == "Protection")
                && Named(gives.Objects).Any(who => (gives.Duration is not DuringPhase during || Characteristics.PhaseHolds(during.Phase, state, holder)) && Resolver.Players(state, who, holder.Controller, holder.Id).Contains(player))
                && keywords.Where(k => k.Parameter is not null).SelectMany(KeywordAbilities.NamesOf).Any(named => Covers(named, holder)))
                return true;
        return false;
    }

    /// <summary>Whether <paramref name="player"/> can be the target of a spell or ability <paramref name="by"/> controls from <paramref name="source"/>: as below, and not one they have protection from.</summary>
    public static bool Targetable(GameState state, PlayerId player, PlayerId by, ObjectId? source, bool triggered = false) =>
        Targetable(state, player, by) && (triggered || !PlayerHas(state, player, Characteristics.TargetedBySpellsOrActivated)) && !(source is { } from && state.Object(from) is { } origin
            && (PlayerProtectedFrom(state, player, origin) || player != by && HexproofFrom(state, player, origin) && !TargetableDespiteHexproof(state, player, by)));

    /// <summary>"You gain hexproof from blue and from black until end of turn" (Veil of Summer): whether <paramref name="source"/> is of such a quality.</summary>
    static bool HexproofFrom(GameState state, PlayerId player, GameObject source) =>
        state.LifeGainBanList.Any(ban => ban.Action is { } held && held.StartsWith(PlayerKeyword + KeywordAbilities.HexproofFrom, StringComparison.Ordinal) && ban.Players.Contains(player)
            && Keywords.QualityCovers(state, held[(PlayerKeyword + KeywordAbilities.HexproofFrom).Length..], source, Characteristics.Of(state, source), player, null, null));

    /// <summary>Whether <paramref name="player"/> can be the target of a spell or ability <paramref name="by"/> controls: not with shroud, and with hexproof only their own.</summary>
    public static bool Targetable(GameState state, PlayerId player, PlayerId by) =>
        !PlayerHas(state, player, "Shroud") && (player == by || !PlayerHas(state, player, "Hexproof") || TargetableDespiteHexproof(state, player, by));

    /// <summary>
    /// "Your opponents and permanents your opponents control with hexproof can be the targets of spells and abilities you
    /// control as though they didn't have hexproof": a standing rule of a permanent <paramref name="by"/> controls naming
    /// <paramref name="player"/> among the players it is about (the permanents it names are read by Resolver.Protected).
    /// </summary>
    /// <summary>The player-rule action a lasting "can be the target of … you control as though they didn't have hexproof" records for its players.</summary>
    public static string TargetableDespiteHexproofBy(PlayerId by) => $"TargetableDespiteHexproof:{by.Value}";

    static bool TargetableDespiteHexproof(GameState state, PlayerId player, PlayerId by)
    {
        if (state.LifeGainBanList.Any(x => x.Action == TargetableDespiteHexproofBy(by) && x.Players.Contains(player)))
            return true;
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            if (effect is CanAsThough { Action: Characteristics.TargetedAction, Keyword: "Hexproof", Had: false, By: null or PlayerSelector { Kind: PlayerKind.You } } asThough
                && source.Controller == by
                && (asThough.Objects is Union union ? union.Members : [asThough.Objects]).OfType<PlayerSelector>()
                    .Any(who => Resolver.Players(state, who, source.Controller, source.Id).Contains(player)))
                return true;
        return false;
    }

    /// <summary>Whether <paramref name="searcher"/> may search a library now, offering to pay {2} for each Leonin Arbiter-style effect not yet ignored this turn.</summary>
    public bool CanSearchLibrary(PlayerId searcher)
    {
        if (Barred(searcher, "SearchLibraries"))
            return false;
        foreach (var (effect, source) in Characteristics.ActiveStatics(State).ToList())
            if (effect is PlayerCant { Duration: null, Action: "SearchLibrariesUnlessPaidTwo" } cant
                && Resolver.Players(State, cant.Player ?? new PlayerSelector(PlayerKind.EachPlayer), source.Controller, source.Id).Contains(searcher)
                && State.Object(source.Id)?.Chosen($"IgnoreSearchTax:{searcher.Value}") != State.Turn.ToString())
            {
                var tax = ManaCost.Parse("{2}");
                if (!ManaPayment.CanPay(State, searcher, tax)
                    || !Decide(new YesNo(searcher, $"Pay {{2}} to ignore {source.Card.Name} until end of turn?")).Yes
                    || !Pay(searcher, tax))
                    return false;
                Emit(new ChoiceRecorded(source.Id, $"IgnoreSearchTax:{searcher.Value}", State.Turn.ToString()));
            }
        return true;
    }

    /// <summary>Whether <paramref name="player"/> can't draw another card now: none at all, or no more than the one already drawn this turn.</summary>
    bool CantDraw(PlayerId player) =>
        Barred(player, "DrawCards")
        || Barred(player, "DrawMoreThanOne") && State.ThisTurnEventList.OfType<Drew>().Any(x => x.Player == player && x.Card is not null);

    /// <summary>Whether <paramref name="player"/> can't pay life as a cost ("players can't pay life or sacrifice creatures to cast spells or activate abilities").</summary>
    public bool CantPayLife(PlayerId player) =>
        Barred(player, "PayLifeOrSacrificeCreaturesAsCosts") || Barred(player, "PayLifeOrSacrificeNonlandPermanentsAsCosts") || Barred(player, "ChangeLifeTotal") || Barred(player, LosingLife);

    /// <summary>
    /// Whether <paramref name="player"/> can't pay life as a cost to cast a spell or activate an ability: <see cref="CantPayLife"/>, or
    /// "players can't pay life to cast spells or to activate abilities that aren't mana abilities" unless it's a mana ability's.
    /// </summary>
    public bool CantPayLifeAsCost(PlayerId player, bool manaAbility = false) =>
        CantPayLife(player) || !manaAbility && Barred(player, "PayLifeAsCostsExceptManaAbilities");

    /// <summary>Whether <paramref name="player"/> can't sacrifice <paramref name="permanent"/> as a cost: a creature, or a nonland permanent, under those rules.</summary>
    public bool CantSacrificeAsCost(PlayerId player, GameObject permanent) => CantSacrificeAsCost(State, player, permanent);

    /// <summary>The same, asked as mana is counted (a Lotus Petal under Yasharn, Implacable Earth makes none).</summary>
    internal static bool CantSacrificeAsCost(GameState state, PlayerId player, GameObject permanent)
    {
        if (permanent is null)
            return false;
        var traits = Characteristics.Of(state, permanent);
        return traits.Cant("BeSacrificed")
            || traits.IsCreature && Barred(state, player, "PayLifeOrSacrificeCreaturesAsCosts")
            || !traits.Types.Contains("Land") && Barred(state, player, "PayLifeOrSacrificeNonlandPermanentsAsCosts");
    }

    /// <summary>
    /// The life <paramref name="player"/> loses to <paramref name="amount"/> damage: all of it, unless "damage that would reduce your
    /// life total to less than 1 reduces it to 1 instead" holds for them (a permanent's rule, or one an effect set up for the turn).
    /// </summary>
    int LifeLostToDamage(PlayerId player, int amount)
    {
        if (Barred(player, LosingLife) || Barred(player, LosingLifeToDamage) || Barred(player, "ChangeLifeTotal"))
            return 0;
        var life = State.Player(player).Life;
        foreach (var (floor, reducedTo) in LifeFloors(player))
            if (life - amount < floor)
                amount = Math.Max(0, life - reducedTo);
        return amount;
    }

    IEnumerable<(int Floor, int ReducedTo)> LifeFloors(PlayerId player)
    {
        foreach (var held in State.LifeGainBanList)
            if (held.Action?.Split(':') is ["LifeTotalFloor", var floor, var reducedTo] && held.Players.Contains(player))
                yield return (int.Parse(floor), int.Parse(reducedTo));
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is LifeTotalFloor standing && Resolver.Players(State, standing.Player ?? new PlayerSelector(PlayerKind.You), source.Controller, source.Id).Contains(player))
            {
                var ctx = EffectContext.Snapshot(State, source.Controller, source.Id);
                yield return (Quantities.Evaluate(standing.Floor, ctx) ?? 1, Quantities.Evaluate(standing.ReducedTo, ctx) ?? 1);
            }
    }

    /// <summary>
    /// "Creatures entering don't cause abilities to trigger", "creatures entering or dying don't cause abilities to trigger":
    /// whether this event is such a permanent's entering or dying while a permanent says so. What entered is judged as it
    /// is on the battlefield, and what died as it last was there (as are the permanents saying so).
    /// </summary>
    bool CausesNoTriggers(GameEvent evt, GameState before, GameState after) =>
        TriggerSilencers(evt, before, after).Any(x => x.Rule.Holders is null);

    /// <summary>
    /// "Permanents entering don't cause abilities of permanents your opponents control to trigger": whether the trigger
    /// this event set off is one a standing rule keeps from triggering, being an ability of a permanent the rule names.
    /// </summary>
    /// <summary>"Ward abilities of those creatures don't trigger": a trigger a keyword gave its source, which a static silences.</summary>
    static bool KeywordSilenced(PendingTrigger trigger, GameState after) =>
        trigger.Source is { } source && KeywordAbilities.ExpandedFrom.TryGetValue(trigger.Ability, out var keyword)
        && Characteristics.ActiveStatics(after).Any(x => x.Effect is KeywordDoesntTrigger { Objects: ObjectSelector silenced } rule && rule.Keyword == keyword
            && Filters.Matches(after, silenced.Filter, after.Object(source.Id) ?? source, x.Source.Controller, x.Source.Id));

    bool Silenced(PendingTrigger trigger, IReadOnlyList<(EventsDontTrigger Rule, GameObject Source)> silencers, GameState after) =>
        silencers.Any(x => x.Rule.Holders is ObjectSelector holders && Filters.Matches(after, holders.Filter, trigger.Source, x.Source.Controller, x.Source.Id));

    /// <summary>
    /// The standing rules that keep this event (a permanent entering or dying) from causing abilities to trigger, each with its source; of a dying one
    /// also those of the permanents that left the battlefield together with it, before it in the log (603.10a: Hushbringer and the others under a Wrath of God).
    /// </summary>
    List<(EventsDontTrigger Rule, GameObject Source)> TriggerSilencers(GameEvent evt, GameState before, GameState after, IReadOnlyList<(GameObject Object, GameState Before)> together = null)
    {
        List<(EventsDontTrigger, GameObject)> found = [];
        if (evt is not ZoneMoved moved)
            return found;
        var entering = moved.To == Zone.Battlefield && moved.From != Zone.Battlefield;
        var dying = moved.From == Zone.Battlefield && moved.To == Zone.Graveyard;
        if (!entering && !dying)
            return found;
        var state = entering ? after : before;
        if (state.Object(moved.Object) is not { } subject)
            return found;
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            if (effect is EventsDontTrigger silence && silence.Events.Contains(entering ? "Entering" : "Dying")
                && SilencedKinds(silence.Objects).Any(kind => Filters.Matches(state, kind.Filter, subject, source.Controller, source.Id)))
                found.Add((silence, source));
        if (dying)
            foreach (var (gone, then) in together ?? [])
                found.AddRange(TriggerSilencers(evt, then, after).Where(x => x.Item2.Id == gone.Id && !found.Any(y => y.Item2.Id == gone.Id)));
        return found;
    }

    /// <summary>Whether a permanent with this card would have lost some of what it says by what the battlefield holds ("nonbasic lands are mountains", "lands lose all abilities except mana abilities").</summary>
    static bool LosesAsItEnters(CardDefinition card, Characteristics there) =>
        card.Abilities.Any(x => x is ReplacementAbility or EffectLine && !there.Abilities.Contains(x));

    /// <summary>The kinds of permanent an "… entering don't cause abilities to trigger" names; none when it isn't understood.</summary>
    public static IReadOnlyList<ObjectSelector> SilencedKinds(Selector objects) =>
        objects switch
        {
            ObjectSelector one => [one],
            Union { Members: var members } when members.All(x => x is ObjectSelector) => members.Cast<ObjectSelector>().ToList(),
            _ => [],
        };

    /// <summary>
    /// "No more than one creature can attack each combat", "no more than two creatures can attack you each combat", "no more
    /// than one creature can block each combat": the most that may against <paramref name="defender"/>, or null for no limit.
    /// <paramref name="playerOnly"/> splits "attack you" (<c>true</c>) from global limits (<c>false</c>); <c>null</c> merges both.
    /// </summary>
    int? CombatantLimitFor(string action, PlayerId defender, bool? playerOnly = null)
    {
        int? most = null;
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is CombatantLimit limit && limit.Action == action
                && (playerOnly != true && limit.Recipient is null || playerOnly != false && limit.Recipient is PlayerSelector { Kind: PlayerKind.You } && source.Controller == defender)
                && Quantities.Evaluate(limit.Count, EffectContext.Snapshot(State, source.Controller, source.Id)) is { } count)
                most = Math.Min(most ?? count, count);
        return most;
    }

    int? CombatantLimitForObject(string action, ObjectId recipient)
    {
        int? most = null;
        if (State.Object(recipient) is { } target)
            foreach (var ability in Characteristics.Of(State, target).Abilities.OfType<StaticAbility>())
                if (ability.Effect is CombatantLimit { Recipient: Self } selfLimit && selfLimit.Action == action
                    && Quantities.Evaluate(selfLimit.Count, EffectContext.Snapshot(State, target.Controller, target.Id)) is { } selfCount)
                    most = Math.Min(most ?? selfCount, selfCount);
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is CombatantLimit limit && limit.Action == action
                && (limit.Recipient is Self && source.Id == recipient
                    || limit.Recipient is ObjectSelector sel && Resolver.Objects(sel, EffectContext.Snapshot(State, source.Controller, source.Id)).Contains(recipient))
                && Quantities.Evaluate(limit.Count, EffectContext.Snapshot(State, source.Controller, source.Id)) is { } count)
                most = Math.Min(most ?? count, count);
        return most;
    }

    /// <summary>True while a spell's or ability's costs are being paid, so a sacrifice chosen then is one made as a cost.</summary>
    public bool PayingCosts { get; private set; }

    /// <summary>
    /// While an effect that moves some of a group resolves, where they go ("to put into your hand", "to exile"): a choice of
    /// "one of them" says what the pick is for (Expressive Iteration picks three times from one pile). Null otherwise.
    /// </summary>
    public string ChoosingFor { get; set; }

    CostPayment _payment;

    /// <summary>Runs <paramref name="pay"/> as the paying of a cost; what is chosen meanwhile is chosen knowing <paramref name="payment"/>.</summary>
    T AsCost<T>(Func<T> pay, CostPayment payment = null)
    {
        var (outer, before) = (PayingCosts, _payment);
        (PayingCosts, _payment) = (true, payment);
        try { return pay(); }
        finally { (PayingCosts, _payment) = (outer, before); }
    }
}
