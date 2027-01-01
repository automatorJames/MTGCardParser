namespace MTGEngine.Core;

/// <summary>A triggered ability that has triggered: its source, the ability, and what it triggered on.</summary>
public sealed record PendingTrigger(GameObject Source, TriggeredAbility Ability, TargetRef? Subject, PlayerId Controller, DelayedTrigger Delayed = null, int AbilityIndex = -1, ObjectId? Bound = null, int? Amount = null)
{
    /// <summary>"Whenever one or more creatures you control attack, they …": all the things the one trigger is about.</summary>
    public ImmutableList<TargetRef> Group { get; init; }

    /// <summary>
    /// The zone-change count of the object it's about as the event happened, before state-based actions: a creature dealt
    /// lethal combat damage by Kaldra Compleat's bearer is in the graveyard by the time the trigger goes on the stack, a new
    /// object "exile that creature" can't find (rule 400.7). Kept for a subject on the battlefield, and used only if it has left
    /// by the time the trigger goes on the stack; -1 where not kept.
    /// </summary>
    public int SubjectZoneChanges { get; init; } = -1;

    /// <summary>"When you cycle this card, create an x/x … shark" (Shark Typhoon): the X paid for the cycling that set this off.</summary>
    public int? X { get; init; }

    /// <summary>"Whenever you put one or more counters on …": the kind that was put (<see cref="CountersTogether"/>).</summary>
    public string CounterKind { get; init; }

    /// <summary>"Whenever you activate an ability, … copy that ability": the ability on the stack that set this off.</summary>
    public TargetRef? Activated { get; init; }

    /// <summary>Of a reflexive trigger ("when you do, …"), what it knows of what was done (Reflexive.cs); null for any other.</summary>
    public WhatWasDone Done { get; init; }
}

/// <summary>Matches the IR's trigger events against the game's events.</summary>
public static partial class Triggers
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriggeredAbility, object> _fromGraveyard = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, object> _graveyardCards = new();

    /// <summary>A return performed during untap itself, as for Undiscovered Paradise.</summary>
    internal static bool ReturnsDuringUntap(DelayedTrigger delayed) => delayed is
    {
        When: PhaseEvent { At: { Phase: "UntapStep", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } },
        Effect: ChangeZone { Objects: Self, To.Zone: "Hand" },
    };

    /// <summary>Whether a triggered ability works from its card's graveyard.</summary>
    public static bool WorksFromGraveyard(TriggeredAbility ability) =>
        (bool)_fromGraveyard.GetValue(ability, x => !OwnEvent(x.Trigger) && MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(node =>
            node is IsInZone { Object: Self, Place.Zone: "Graveyard" }
            // "Whenever another phoenix you control dies, you may cast this card from your graveyard" (Syrix, Sproutback Trudge).
            || node is MayPlayFrom { From.Zone: "Graveyard", Plays: [{ What: Self }] }
            || node is ObjectSelector { Filter: { Zone.Zone: "Graveyard", With: { } with } } && with.Any(w => w is Related { Relation: Relation.Is, To: Self })));

    /// <summary>
    /// Whether a graveyard ability works on the battlefield as well: its condition names this card there too ("if this card is in
    /// your graveyard or on the battlefield", "triggers only if this is on the battlefield or if this is in your graveyard and …").
    /// </summary>
    static bool AlsoOnBattlefield(TriggeredAbility ability) =>
        ability.If is Or { Conditions: var either } && either.Any(c => c is IsInZone { Object: Self, Place.Zone: nameof(Zone.Battlefield) });

    /// <summary>
    /// What happens to the card itself on the battlefield, or to what it's attached to ("when enchanted creature dies, you may return this
    /// card from your graveyard", Reins of the Vinesteed): it triggers from there, wherever the card is by the time it resolves.
    /// </summary>
    static bool OwnEvent(Event trigger) => trigger is ObjectEvent { Subject: Self or ObjectSelector { Quantifier: Quantifier.Attached } } || trigger is EitherEvent either && either.Events.Any(OwnEvent);

    static bool HasGraveyardTriggers(CardDefinition card) =>
        (bool)_graveyardCards.GetValue(card, x => x.Abilities.OfType<TriggeredAbility>().Any(WorksFromGraveyard));

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriggeredAbility, object> _whileSuspended = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, object> _suspendedCards = new();

    /// <summary>Whether a triggered ability works from exile ("at the beginning of your upkeep, if this card is exiled with an egg counter on it, …"), excluding suspend's own.</summary>
    /// <summary>Of a "becomes attached to a creature you control" trigger, whether what it became attached to is such.</summary>
    static bool AttachedHostFits(ObjectEvent trigger, ObjectId host, GameObject source, GameState after) =>
        trigger.Other is not ObjectSelector { Filter: { } hostFilter } || after.Object(host) is { } attachedTo && Filters.Matches(after, hostFilter with { Zone = null }, attachedTo, source.Controller, source.Id);

    internal static bool WorksFromExile(TriggeredAbility ability) =>
        ability.If is IsInZone { Object: Self, Place: { Zone: nameof(Zone.Exile), State: not "Suspended" } }
        || ability.Effect is Conditional { If: IsInZone { Object: Self, Place: { Zone: nameof(Zone.Exile), State: not "Suspended" } } }
        || ability.Effect is Sequence { Steps: [Conditional { If: IsInZone { Object: Self, Place: { Zone: nameof(Zone.Exile), State: not "Suspended" } } }, ..] };

    /// <summary>"Whenever an opponent casts a spell, if this card is suspended, remove a time counter from it": a triggered ability that works while its card is suspended, in exile.</summary>
    public static bool WorksWhileSuspended(TriggeredAbility ability) =>
        (bool)_whileSuspended.GetValue(ability, x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(node => node is IsInZone { Object: Self, Place: { Zone: "Exile", State: "Suspended" } }));

    internal static bool HasSuspendedTriggers(CardDefinition card) =>
        (bool)_suspendedCards.GetValue(card, x => x.Abilities.OfType<TriggeredAbility>().Any(WorksWhileSuspended));

    /// <summary>The triggered abilities that <paramref name="evt"/> sets off, given the state just after it (and the state just before, for leaves-the-battlefield triggers).</summary>
    /// <param name="lookBack">
    /// 603.10a: for one of several permanents leaving the battlefield at once, those that left before it in the same event, as each
    /// was just before it left: under a board wipe, "whenever another creature dies" sees every creature dying with it.
    /// </param>
    public static IEnumerable<PendingTrigger> For(GameEvent evt, GameState after, GameState before, IReadOnlyList<(GameObject Object, GameState Before)> lookBack = null)
    {
        if (Unheard(evt))
#if VERIFY_QUIET
        {
            if (Heard(evt, after, before, lookBack).Any())
                throw new InvalidOperationException($"VERIFY_QUIET: {evt} triggers something");
            return [];
        }
#else
            return [];
#endif
        return Heard(evt, after, before, lookBack);
    }

    /// <summary>
    /// The events no ability triggers on: the game's own bookkeeping, most of what happens (two in five are priority given and passed).
    /// One that <see cref="Match"/> or anything else here comes to look for has to leave this list.
    /// </summary>
    internal static bool Unheard(GameEvent evt) =>
        evt is PriorityGiven or Passed or ManaPaid or ResolutionBegan or TurnBegan or TurnBeganWith or TemporaryEffectsExpired or TemporaryEffectAdded
            or SummoningSicknessCleared or DamageRemoved or CombatEnded or AttackersAvailable or BeganAhead or HouseRuled;

    static IEnumerable<PendingTrigger> Heard(GameEvent evt, GameState after, GameState before, IReadOnlyList<(GameObject Object, GameState Before)> lookBack)
    {
        // Permanents on the battlefield now, plus the object that just left it (its own leaves/dies triggers look back).
        var sources = after.Battlefield.Concat(after.Emblems).ToList();
        GameObject leaving = null;
        Dictionary<GameObject, GameState> lookedBack = new(ReferenceEqualityComparer.Instance);
        if (evt is ZoneMoved { From: Zone.Battlefield } left && before.Object(left.Object) is { } leaver)
        {
            sources.Add(leaver);
            leaving = leaver;
            foreach (var (earlier, then) in lookBack ?? [])
                if (earlier.Id != leaver.Id && !sources.Any(x => x.Id == earlier.Id))
                {
                    sources.Add(earlier);
                    lookedBack[earlier] = then;
                }
        }
        // "Whenever a player sacrifices another permanent" of one sacrificed with it, and gone first (Mazirek's ruling, 603.10a);
        // "whenever a spell or ability an opponent controls destroys …" of one destroyed with it (Karmic Justice).
        if (evt is Sacrificed or Destroyed)
            foreach (var (earlier, then) in lookBack ?? [])
                if (!sources.Any(x => x.Id == earlier.Id))
                {
                    sources.Add(earlier);
                    lookedBack[earlier] = then;
                }
        // "When this creature exploits a creature", of one that exploited itself: it has left by now, and is looked at as it last was.
        if (evt is KeywordActionTaken { Keyword: "Exploit", Object: { } exploited, Other: { } itself } && exploited == itself && after.LastKnownOf(exploited) is { } hadBeen && !sources.Any(x => x.Id == exploited))
            sources.Add(hadBeen);
        // "Whenever this creature phases out": what just phased out, as it was.
        GameObject phasedOut = null;
        if (evt is PhaseChanged { Out: true, Object: var gone } && before.Object(gone) is { Zone: Zone.Battlefield, PhasedOut: false } wasHere)
        {
            sources.Add(wasHere);
            phasedOut = wasHere;
        }
        // "When a spell or ability an opponent controls causes you to discard this card": the card itself, now in the graveyard.
        GameObject thrownAway = null;
        if (evt is Discarded { Card: var thrown } && after.Object(thrown) is { } discardedCard && !sources.Any(x => x.Id == thrown))
            sources.Add(thrownAway = discardedCard);
        // "When this card is put into your graveyard from your library": likewise; and "when Emrakul is put into a graveyard from
        // anywhere", from a hand too (discarded by Nahiri's +2, its graveyard wasn't shuffled away) or the stack.
        GameObject justBuried = null;
        if (evt is ZoneMoved { From: not Zone.Battlefield, To: Zone.Graveyard, Object: var milled, From: var buriedFrom } && after.Object(milled) is { } milledCard && !sources.Any(x => x.Id == milled))
        {
            sources.Add(milledCard);
            if (buriedFrom != Zone.Library)
                justBuried = milledCard;
        }

        // "When you lose control of {this}, draw two cards": an ability of the player who controlled it until now (603.10d).
        GameObject lostFrom = null;
        if (evt is ControlChanged { Object: var handedOver } && before.Object(handedOver) is { } had && after.Object(handedOver) is { Zone: Zone.Battlefield } has && had.Controller != has.Controller)
            sources.Add(lostFrom = has with { Controller = had.Controller });

        // "When this card is put into your hand from your graveyard": the card itself, now in hand.
        GameObject raisedUp = null;
        if (evt is ZoneMoved { From: Zone.Graveyard, To: Zone.Hand, Object: var raised } && after.Object(raised) is { } raisedCard && !sources.Any(x => x.Id == raised))
            sources.Add(raisedUp = raisedCard with { Controller = raisedCard.Owner });

        // "Whenever a time counter is removed from this card while it's exiled": the card itself, in exile.
        if (evt is CountersChanged { Kind: "time", Delta: < 0, Object: var ticked } && after.Object(ticked) is { Zone: Zone.Exile } tickedCard && !sources.Any(x => x.Id == ticked))
            sources.Add(tickedCard with { Controller = tickedCard.Owner });

        // "When this card becomes plotted": the card itself, in exile.
        if (evt is ChoiceRecorded { Kind: "PlottedTurn", Object: var plotted } && after.Object(plotted) is { Zone: Zone.Exile } plottedCard && !sources.Any(x => x.Id == plotted))
            sources.Add(plottedCard with { Controller = plottedCard.Owner });

        // "Whenever you cast a multicolored spell, you may return this card from your graveyard to your hand", "at the beginning
        // of your upkeep, if this card is in your graveyard, …": cards in graveyards, for the abilities that work there.
        HashSet<ObjectId> inGraveyards = [];
        foreach (var player in after.Players)
            foreach (var card in player.Graveyard.Select(after.Object))
                // Not one that lost its abilities there ("cards in graveyards lose all abilities").
                if (card is not null && HasGraveyardTriggers(card.Card) && !sources.Any(x => x.Id == card.Id) && !Characteristics.Of(after, card).LostAbilities)
                {
                    sources.Add(card with { Controller = card.Owner });
                    inGraveyards.Add(card.Id);
                }

        // "Whenever an opponent casts a spell, if this card is suspended, …": suspended cards in exile, for the abilities
        // that work there (the intervening "if" judged as it triggers here, and again as it resolves).
        // "At the beginning of your upkeep, if this card is exiled with an egg counter on it, …": exiled cards with exile-zone triggers.
        HashSet<ObjectId> suspendedCards = [];
        HashSet<ObjectId> exiledCards = [];
        foreach (var player in after.Players)
            foreach (var card in player.ZoneList(Zone.Exile).Select(after.Object))
                if (card is not null && CardFacts.Of(card.Card).TriggersInExile && !sources.Any(x => x.Id == card.Id) && !Characteristics.Of(after, card).LostAbilities)
                {
                    if (HasSuspendedTriggers(card.Card) && Game.IsSuspended(after, card))
                    {
                        sources.Add(card with { Controller = card.Owner });
                        suspendedCards.Add(card.Id);
                    }
                    else if (card.Card.Abilities.OfType<TriggeredAbility>().Any(WorksFromExile))
                    {
                        sources.Add(card with { Controller = card.Owner });
                        exiledCards.Add(card.Id);
                    }
                }

        foreach (var source in sources)
        {
            // What just left has the abilities it had there, granted ones too ("when it dies or is exiled, return it").
            var judged = ReferenceEquals(source, leaving) || ReferenceEquals(source, phasedOut) ? before : lookedBack.TryGetValue(source, out var then) ? then : after;
            if (judged.Temporary.Any(x => x.Target == source.Id && x.LosesAbilities))
                continue;
            var inGraveyard = inGraveyards.Contains(source.Id);
            // What left together with others had the abilities it had with them there ("as long as this creature is paired with another
            // creature, each of those creatures has 'when this creature dies, draw cards equal to its power'": Doom Weaver).
            var asItWas = source;
            if (ReferenceEquals(source, leaving) && lookBack is [var (_, whole), ..] && whole.Object(source.Id) is { Zone: Zone.Battlefield } there && there.ZoneChangeCount == source.ZoneChangeCount)
                (judged, asItWas) = (whole, there);
            // 603.10a: of a permanent leaving the battlefield, what stays hears with the abilities it had just before: the creature that is the
            // seventh card of the graveyard isn't seen by what an enchantment has "as long as there are seven or more cards" there (Decaying Soil).
            else if (leaving is not null && ReferenceEquals(judged, after) && source.Zone == Zone.Battlefield && (lookBack is [var (_, first), ..] ? first : before) is var earlierState
                && earlierState.Object(source.Id) is { Zone: Zone.Battlefield } stayed && stayed.ZoneChangeCount == source.ZoneChangeCount)
                (judged, asItWas) = (earlierState, stayed);
            var traits = inGraveyard ? null : Characteristics.Of(judged, asItWas);
            if (traits is { Facts.Triggers: false })
                continue;
            var abilities = inGraveyard ? source.Card.Abilities : traits.Abilities;
            for (var index = 0; index < abilities.Count; index++)
            {
                if (abilities[index] is not TriggeredAbility ability)
                    continue;
                if (lostFrom is not null && source.Id == lostFrom.Id && ReferenceEquals(source, lostFrom) != ability.Trigger is ObjectEvent { Subject: Self, Events: ["ControlLost"] })
                    continue;
                // A card just returned to its owner's hand: only its "when this card is put into your hand from your graveyard".
                if (ReferenceEquals(source, raisedUp) && ability.Trigger is not ObjectEvent { Events: ["PutIntoYourHandFromYourGraveyard"] })
                    continue;
                // A card just put into a graveyard from a hand or the stack: only its own "when this is put into a graveyard".
                if (ReferenceEquals(source, justBuried) && ability.Trigger is not ObjectEvent { Subject: Self })
                    continue;
                // A card just discarded: only its own "when you discard this card", not its "whenever you discard one or more cards", which works on
                // the battlefield (Magmakin Artillerist, cycled, fired twice).
                if (ReferenceEquals(source, thrownAway) && !OwnEvent(ability.Trigger) && !WorksFromGraveyard(ability))
                    continue;
                // An ability about "this card in your graveyard" works there and nowhere else.
                if (WorksFromGraveyard(ability) != inGraveyards.Contains(source.Id) && (inGraveyards.Contains(source.Id) || source.Zone == Zone.Battlefield)
                    && !(source.Zone == Zone.Battlefield && AlsoOnBattlefield(ability)))
                    continue;
                // An ability about "this card is suspended" likewise works in exile and nowhere else.
                if (WorksWhileSuspended(ability) != suspendedCards.Contains(source.Id) && (suspendedCards.Contains(source.Id) || source.Zone == Zone.Battlefield))
                    continue;
                // An ability about "if this card is exiled …" likewise works in exile and nowhere else (Darigaaz Reincarnated).
                if (WorksFromExile(ability) != exiledCards.Contains(source.Id) && (exiledCards.Contains(source.Id) || source.Zone == Zone.Battlefield))
                    continue;
                // "This ability triggers only once each turn": the limit follows the ability it limits.
                if (index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits limits && limits.Timings.Any(t => t.Kind is nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.Once))
                    && after.Activations.GetValueOrDefault($"{source.Id}:{index}") > 0)
                    continue;
                // "Do this only once each turn": done already, there is nothing left to trigger for.
                if (index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits { Timings: [{ Kind: nameof(TimingKind.DoneOnceEachTurn) }] } && Game.DoneThisTurn(after, source, index))
                    continue;
                // "This ability triggers only twice each turn" (Nadu, Winged Wisdom).
                if (index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits several
                    && several.Timings.FirstOrDefault(t => t.Kind == nameof(TimingKind.TimesEachTurn))?.Times is Fixed { Value: var most }
                    && after.Activations.GetValueOrDefault($"{source.Id}:{index}") >= most)
                    continue;
                // "This ability triggers only once": once in the permanent's life; a new object after a zone change starts afresh (400.7).
                if (index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits lifetime && lifetime.Timings.Any(t => t.Kind == nameof(TimingKind.Once))
                    && source.Chosen(Game.TriggeredOnceKey(index)) is not null)
                    continue;
                // "Whenever you cycle another card for the first time each turn".
                // "Whenever you gain life during your turn", "… for the first time during each of your turns".
                if (ability.Trigger is PlayerEvent { Timing: "DuringYourTurn" or "FirstTimeDuringEachOfYourTurns" } && after.ActivePlayer != source.Controller)
                    continue;
                if (ability.Trigger is PlayerEvent { Timing: "FirstTimeEachTurn" or "FirstTimeDuringEachOfYourTurns" } && (after.Activations.GetValueOrDefault($"{source.Id}:{index}") > 0 || HappenedBeforeItCame(ability.Trigger, source, after, before)))
                    continue;
                if (ability.Trigger is EffectEvent { Timing: "FirstTimeEachTurn" } && (after.Activations.GetValueOrDefault($"{source.Id}:{index}") > 0 || HappenedBeforeItCame(ability.Trigger, source, after, before)))
                    continue;
                // "Whenever this creature attacks for the first time each turn", "… becomes the target of a spell or ability for the first time each turn".
                if (ability.Trigger is ObjectEvent { Only: "FirstTimeEachTurn" } firstly && (after.Activations.GetValueOrDefault($"{source.Id}:{index}") > 0
                    // (Of others than itself, what happened before it came counts: Crawling Sensation, Akim.)
                    || firstly.Subject is ObjectSelector && HappenedBeforeItCame(firstly, source, after, before)))
                    continue;
                // "Whenever a mutant you control dies during your turn", "when this creature dies during combat": only then.
                if (ability.Trigger is ObjectEvent { Only: "YourTurn" or "DuringYourTurn" } && after.ActivePlayer != source.Controller)
                    continue;
                if (ability.Trigger is ObjectEvent { Only: "DuringCombat" } && !Game.IsCombatStep(after.Step))
                    continue;
                if (ability.Trigger is CombatEncounterEvent encounter)
                {
                    // "… blocks or becomes blocked by one or more creatures" (Godsend): once, however many; "those creatures" are all of them.
                    if (encounter.Other is ObjectSelector { Count: Special { Kind: "OneOrMore" } })
                    {
                        foreach (var met in Encounters(encounter, evt, source, after).GroupBy(x => x.Subject))
                            yield return new PendingTrigger(source, ability, met.First().Other, source.Controller, AbilityIndex: index, Bound: met.Key) { Group = [.. met.Select(x => x.Other)] };
                        continue;
                    }
                    foreach (var (other, subject) in Encounters(encounter, evt, source, after))
                        yield return new PendingTrigger(source, ability, other, source.Controller, AbilityIndex: index, Bound: subject);
                }
                else if (Match(ability.Trigger, evt, source, after, before) is { } matched && matched.Fires && !(ability.Trigger is ObjectEvent { Only: ItsFirstTimeEachTurn } && HappenedToIt(ability.Trigger, matched, source, after, before)))
                {
                    var together = OfOneOrMore(ability.Trigger, source.Id, matched.Subject);
                    yield return new PendingTrigger(source, OfThatKind(ability, evt), matched.Subject, source.Controller, Bound: matched.Bound, AbilityIndex: index, Amount: matched.Amount)
                    {
                        // (Of "whenever one or more creatures you control deal combat damage to a player", the creatures - the
                        // damage's subject is the player, and the creature that dealt it is what's bound.)
                        // (Of "whenever you attack with one or more wraiths", the wraiths: the trigger is about the player.)
                        Group = matched.Group is { } those ? those
                            : !together ? null
                            : matched is { Subject.IsPlayer: true, Bound: { } dealer } ? [TargetRef.Of(dealer)]
                            : matched.Subject is { } first ? [first, .. matched.Others ?? []] : null,
                        Activated = matched.Activated,
                        CounterKind = evt is CountersChanged { Delta: > 0, Kind: var put } ? put : null,
                        // "Whenever you cast your first spell with {x} in its mana cost each turn, put x +1/+1 counters on nev": the X
                        // is the spell's, not the permanent's.
                        // "When this creature becomes monstrous, …": the monstrosity's.
                        X = evt is CountersChanged { Kind: "monstrous", X: { } monstrosity } ? monstrosity
                            : KeywordAbilities.CountedAsItLeft.TryGetValue(ability, out var counted) ? Quantities.Evaluate(counted, EffectContext.Snapshot(judged, source.Controller, source.Id))
                            : ability.Trigger is SpellCastEvent && evt is SpellCast { Item.Spell: { } castX } && castX != source.Id
                            && after.Object(castX) is { Card.ManaCost.X: > 0 } withX ? withX.XPaid : null,
                    };
                    // "Whenever a creature you control attacks": once for each that did (an ability limited to once each turn, once).
                    if (!together && matched.Others is { Count: > 0 } others && !(index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits once && once.Timings.Any(t => t.Kind is nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.Once))))
                        for (var each = 0; each < others.Count; each++)
                            yield return new PendingTrigger(source, ability, others[each], source.Controller, Bound: matched.OtherBounds is { } theirs ? theirs[each] : matched.Bound, AbilityIndex: index, Amount: matched.Amount);
                }
            }
        }

        // "You may exert this creature as it attacks. When you do, …": the "when you do" of the line whose exert was just taken.
        if (evt is KeywordActionTaken { Keyword: "Exert", Object: { } exertedId } && after.Object(exertedId) is { } exerted)
        {
            var lines = Characteristics.AbilitiesOf(after, exerted);
            for (var i = 0; i + 1 < lines.Count; i++)
            {
                // (Also under a condition: "if this creature hasn't been exerted this turn, you may exert it as it attacks".)
                var offered = lines[i] is EffectLine { Effect: Conditional { Else: null, Then: Optional conditioned } } ? conditioned : (lines[i] as EffectLine)?.Effect as Optional;
                if (offered is { Effect: AsEventHappens { When: ObjectEvent { Events: var asIt }, Effect: KeywordAction { Actions: [{ Keyword: "Exert" }] } } } && asIt.Contains("Attacks")
                    && lines[i + 1] is EffectLine { Effect: WhenDone done })
                    yield return new PendingTrigger(exerted, new TriggeredAbility(new NamedEvent("Exerted"), done.Effect), TargetRef.Of(exertedId), exerted.Controller, AbilityIndex: i + 1);
            }
        }

        // "When you cycle this card" works from wherever the card went.
        if (evt is AbilityActivated { Item: { Costs: { } paidCosts, Source: { } cycledCard } cycling } && paidCosts.Any(x => x is DiscardThis { Cycling: true }) && (after.Object(cycledCard) ?? before.Object(cycledCard)) is { } cycler)
            foreach (var ability in cycler.Card.Abilities.OfType<TriggeredAbility>())
                if (ability.Trigger is PlayerEvent { Event: "CyclesThisCard" } || ability.Trigger is EitherEvent either && either.Events.Any(x => x is PlayerEvent { Event: "CyclesThisCard" }))
                    yield return new PendingTrigger(cycler, ability, null, cycler.Controller) { X = cycling.X > 0 ? cycling.X : null };

        // "When you cast this spell": the spell's own cast triggers, from the stack (it isn't on the battlefield to be a source above).
        if (evt is SpellCast { Item: { Spell: { } ownId } ownItem } && after.Object(ownId) is { Zone: Zone.Stack } own)
        {
            var ownAbilities = own.Card.Abilities;
            for (var index = 0; index < ownAbilities.Count; index++)
                // (Or written as a cast of this spell: "when you cast this spell, you gain half x life …", Hydroid Krasis.)
                // ("When you cast this spell and whenever this creature attacks", Cityscape Leveler: the cast among either.)
                if (ownAbilities[index] is TriggeredAbility ability && OwnCast(ability.Trigger) is { } castEvent
                    && Match(castEvent, evt, own, after, before) is { Fires: true } matched)
                    yield return new PendingTrigger(own, ability, matched.Subject, ownItem.Controller, Bound: matched.Bound, AbilityIndex: index, Amount: matched.Amount);
        }

        static Event OwnCast(Event trigger) => trigger switch
        {
            SpellCastEvent { Spell: Self } cast => cast,
            ObjectEvent { Subject: Self, Events: var events } cast when events.Contains("Cast") => cast,
            EitherEvent { Events: var either } => either.Select(OwnCast).FirstOrDefault(x => x is not null),
            _ => null,
        };

        // Haunt on a spell: "when this spell card is put into a graveyard after resolving, exile it haunting target creature."
        if (evt is KeywordActionTaken { Keyword: "Haunt", Object: { } hauntingSpell } hauntTaken && after.Object(hauntingSpell) is { Zone: Zone.Graveyard } spellCard)
            yield return new PendingTrigger(spellCard, new TriggeredAbility(new NamedEvent("Haunt"), HauntCreature.AnyCreature()), null, hauntTaken.Player);

        // "When the creature it haunts dies": the haunting card's ability, from exile.
        if (evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard } hauntedDeath && before.Object(hauntedDeath.Object) is { } hauntedOne)
            foreach (var haunter in after.All.Where(x => x.Zone == Zone.Exile && x.Chosen("Haunting") == $"{hauntedOne.Id.Value}:{hauntedOne.ZoneChangeCount}").ToList())
                for (var index = 0; index < haunter.Card.Abilities.Count; index++)
                    if (haunter.Card.Abilities[index] is TriggeredAbility hauntAbility && HauntCreature.Fires(hauntAbility.Trigger))
                        yield return new PendingTrigger(haunter, hauntAbility, TargetRef.Of(hauntedOne.Id), haunter.Owner, AbilityIndex: index);

        // Cipher: "whenever that creature deals combat damage to a player, its controller may cast a copy of the encoded card without paying its mana cost."
        if (evt is DamageDealt { Combat: true, Target.IsPlayer: true, Source: { } encoder } && after.Object(encoder) is { Zone: Zone.Battlefield } host)
            foreach (var encoded in after.All.Where(x => x.Zone == Zone.Exile && x.Chosen("EncodedOn") == host.Id.Value.ToString()).ToList())
                yield return new PendingTrigger(encoded, new TriggeredAbility(new NamedEvent("Cipher"), Game.CastsACopy("Cipher")), null, host.Controller);

        // Recover {cost}: when a creature is put into your graveyard from the battlefield, you may pay the cost; if you do, this card returns from your graveyard to your hand, otherwise it's exiled.
        if (evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard } buried && before.Object(buried.Object) is { } corpse && Characteristics.Of(before, corpse).IsCreature)
            foreach (var card in after.Player(corpse.Owner).Graveyard.Select(after.Object).Where(x => x is not null && x.Id != buried.Object && x.Card.Keywords.Contains("Recover")).ToList())
                if (Game.RecoverFor(card.Card) is { } recover)
                    yield return new PendingTrigger(card, recover, null, card.Owner);

        // Suspend's upkeep and last-counter triggers, from the suspended card in exile.
        foreach (var suspended in Game.SuspendTriggers(evt, after, before))
            yield return suspended;

        // A Siege defeated: "when this battle is defeated, exile it, then you may cast it transformed".
        foreach (var defeated in Game.BattleTriggers(evt, after, before))
            yield return defeated;

        // Persist and undying: a creature that died without a -1/-1 (or +1/+1) counter returns with one.
        if (evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard } died && before.Object(died.Object) is { } fallen)
        {
            // (Had from a permanent that left with it, "other non-Human creatures you control … have undying": as they stood together, 603.10a.)
            var traits = lookBack is [var (_, standing), ..] && standing.Object(fallen.Id) is { Zone: Zone.Battlefield } stood && stood.ZoneChangeCount == fallen.ZoneChangeCount
                ? Characteristics.Of(standing, stood) : Characteristics.Of(before, fallen);
            foreach (var (keyword, counter) in new[] { ("Persist", "-1/-1"), ("Undying", "+1/+1") })
                if (traits.IsCreature && traits.HasKeyword(keyword) && fallen.CountersOf(counter) == 0)
                    yield return new PendingTrigger(fallen, new TriggeredAbility(new NamedEvent(keyword),
                        new Sequence([new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)), UnderControlOf: new PlayerSelector(PlayerKind.OwnerOf, new Self())), new PutCounters(new Self(), new CounterSpec(counter, new Fixed(1)))])), TargetRef.Of(fallen.Id), fallen.Controller);
        }

        // Storm: when it's cast, copy it for each spell cast before it this turn.
        if (evt is SpellCast { Item: { Spell: { } stormId } stormItem } && after.Object(stormId) is { Zone: Zone.Stack } storm && Game.SpellHas(after, storm, "Storm", stormItem.Controller))
        {
            var before_ = after.ThisTurnEventList.OfType<SpellCast>().TakeWhile(x => x.Item.Id != stormItem.Id).Count();
            if (before_ > 0)
                yield return new PendingTrigger(storm, new TriggeredAbility(new NamedEvent("Storm"), new CopySpell(new Self(), new Fixed(before_), NewTargets: true)), null, stormItem.Controller);
        }

        // Gravestorm: when it's cast, copy it for each permanent put into a graveyard this turn.
        if (evt is SpellCast { Item: { Spell: { } gravestormId } gravestormItem } && after.Object(gravestormId) is { Zone: Zone.Stack } gravestorm && Game.SpellHas(after, gravestorm, "Gravestorm", gravestormItem.Controller))
        {
            var gravestormCount = after.ThisTurnEventList.OfType<ZoneMoved>().Count(x => x is { From: Zone.Battlefield, To: Zone.Graveyard });
            if (gravestormCount > 0)
                yield return new PendingTrigger(gravestorm, new TriggeredAbility(new NamedEvent("Gravestorm"), new CopySpell(new Self(), new Fixed(gravestormCount), NewTargets: true)), null, gravestormItem.Controller);
        }

        if (evt is SpellCast { Item: { Spell: { } castId } castItem } && after.Object(castId) is { Zone: Zone.Stack } cast)
            foreach (var pending in Game.CastKeywordTriggers(after, cast, castItem.Controller))
                yield return pending;

        // A saga's chapter abilities trigger as lore counters reach their numbers.
        if (evt is CountersChanged { Kind: "lore", Delta: > 0 } lore && after.Object(lore.Object) is { Zone: Zone.Battlefield } saga)
        {
            var now = saga.CountersOf("lore");
            var was = now - lore.Delta;
            // A saga read ahead enters with its chosen chapter's counters; only that chapter triggers.
            var readAhead = was == 0 && Characteristics.Of(after, saga).HasKeyword("ReadAhead");
            foreach (var chapter in Characteristics.AbilitiesOf(after, saga).OfType<ChapterAbility>())
                if (chapter.Chapters.Any(n => readAhead ? n == now : n > was && n <= now))
                    yield return new PendingTrigger(saga, new TriggeredAbility(new NamedEvent(chapter.Chapters.Contains(saga.Card.FinalChapter ?? -1) ? "FinalChapter" : "Chapter"), chapter.Effect), null, saga.Controller);
        }

        foreach (var delayed in after.DelayedTriggers)
        {
            if (ReturnsDuringUntap(delayed) || delayed.NotInTurn == after.Turn)
                continue;
            // (A token that set it up and has since ceased to exist is still what "it" means, as it last was: "create a token
            // that's a copy of it at the beginning of the next end step".)
            var source = (delayed.Source is { } id ? after.Object(id) ?? before.Object(id) ?? after.LastKnownOf(id) : null)
                ?? new GameObject(new ObjectId(-delayed.Id), new CardDefinition("delayed", ManaCost.Free, [], [], [], null, null, null, [], [], []), delayed.Controller, delayed.Controller, Zone.Command);
            var when = delayed.When;
            // "When it regenerates this way": the shield set up with this trigger was the one used (Game.Destroy).
            if (when is NamedEvent { Kind: Game.RegeneratesThisWay })
            {
                if (evt is Regenerated { Shield: { } used } && used == delayed.Id)
                    yield return new PendingTrigger(source, new TriggeredAbility(when, delayed.Effect), delayed.Subject, delayed.Controller, delayed);
                continue;
            }
            // "If it regenerates this way": no trigger; the regeneration does it (Game.Destroy).
            if (when is NamedEvent { Kind: Game.RegeneratedThisWay })
                continue;
            // "Unless you pay {r}, whenever this creature blocks or becomes blocked by a creature this combat, that creature gains first strike" (Goblin Flotilla): once for each.
            if (when is CombatEncounterEvent encounter)
            {
                if (delayed.AtCombat is null || delayed.AtCombat == Game.CombatsBegun(after))
                    foreach (var (other, met) in Encounters(encounter, evt, source with { Controller = delayed.Controller }, after))
                        yield return new PendingTrigger(source, new TriggeredAbility(when, delayed.Effect), other, delayed.Controller, delayed, Bound: met);
                continue;
            }
            // "On your next turn" is the turn of whoever set the trigger up, whoever the card that did belongs to: a stolen Meandering
            // Towershell, back in its owner's exile, returned in its owner's turn.
            var matchSource = delayed.When is PhaseEvent ? source with { Controller = delayed.Controller } : source;
            // "At the beginning of that player's next upkeep": the player the trigger was set up for; "at the beginning of the first upkeep" (no player) is anyone's.
            if (when is PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer } } phaseEvent)
            {
                var about = delayed.Subject is { IsPlayer: true } who ? who.Player : null;
                when = phaseEvent with { At = phaseEvent.At with { Whose = about is null ? null : new PlayerSelector(PlayerKind.You) } };
                if (about is { } aboutPlayer)
                    matchSource = source with { Controller = aboutPlayer };
            }
            // "That creature attacks during its controller's next combat phase if able": the player who controls what the trigger
            // was set up for, as that phase comes.
            else if (when is PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.ControllerOf } } itsController && delayed.Subject is { IsObject: true } thing)
            {
                when = itsController with { At = itsController.At with { Whose = new PlayerSelector(PlayerKind.You) } };
                if ((after.Object(thing.Object.Value) ?? before.Object(thing.Object.Value)) is { Zone: Zone.Battlefield } held)
                    matchSource = source with { Controller = held.Controller };
                // "At the beginning of each of that player's upkeeps, if that card is exiled, …": a card in exile, its owner's.
                else if (after.Object(thing.Object.Value) is { Zone: Zone.Exile } away)
                    matchSource = source with { Controller = away.Owner };
                else
                    continue;
            }
            // "when that creature dies" names what the effect bound; the subject matched is the one the trigger was set up for.
            if (when is ObjectEvent { Subject: Reference { Text: "that token", Binding: null }, Events: ["LeavesTheBattlefield"] } tokenLeaves
                && delayed.Subjects is { Count: > 0 } tokens && delayed.Subject is null)
                when = tokenLeaves with { Subject = new PinnedTargets(tokens) };
            else if (when is ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Target } or Reference } objectEvent && delayed.Subject is { IsObject: true } bound)
                when = objectEvent with { Subject = new Self() };
            // "Whenever that creature is dealt damage by an attacking creature this turn": the other party named is it.
            else if (when is ObjectEvent { Other: ObjectSelector { Quantifier: Quantifier.Target } or Reference } otherEvent && delayed.Subject is { IsObject: true })
                when = otherEvent with { Other = new Self() };
            // "Exile that creature when this creature leaves the battlefield or you lose control of it": "this creature" is the
            // permanent that set the trigger up, watched for itself, while the trigger stays about what it was set up for.
            var watchesSource = delayed.When is ObjectEvent { Subject: Self } && delayed.Source is not null && delayed.Subject is { IsObject: true } setFor && setFor.Object != delayed.Source;
            var matched = watchesSource ? Match(when, evt, source with { Controller = delayed.Controller }, after, before)
                : when is ObjectEvent && delayed.Subject is { IsObject: true } subject
                ? Match(when, evt, (after.Object(subject.Object.Value) ?? before.Object(subject.Object.Value) ?? source) with { Controller = delayed.Controller }, after, before)
                : Match(when, evt, matchSource, after, before);
            // "At the beginning of that combat": only the combat it was set up for.
            if (matched is { Fires: true } && delayed.AtCombat is { } nth && Game.CombatsBegun(after) != nth)
                matched = null;
            if (matched is { Fires: true })
            {
                // "At the beginning of your next upkeep, if you haven't played it, put it into its owner's graveyard": "it" is the card the trigger was set up for, not the player whose upkeep it is.
                // "It deals an additional 3 damage to that player at the beginning of your next upkeep" (Quenchable Fire): likewise the player it was set up for.
                var about = watchesSource || delayed.Subject is { IsObject: true } && matched.Subject is null or { IsPlayer: true }
                    || delayed is { Subject.IsPlayer: true, When: PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.You } } } ? delayed.Subject : matched.Subject ?? delayed.Subject;
                var together = delayed.When is ObjectEvent { Subject: ObjectSelector { Count: Special { Kind: "OneOrMore" } } };
                // "This turn, whenever an attacking creature deals combat damage to you, it deals that much damage to its controller"
                // (Harsh Justice): "it" is the creature that dealt the damage, bound as an ordinary trigger's is.
                yield return new PendingTrigger(source, new TriggeredAbility(delayed.When, delayed.Effect), about, delayed.Controller, delayed, Bound: matched.Bound, Amount: matched.Amount)
                {
                    Group = delayed.Repeats && together && matched.Subject is { } first ? [first, .. matched.Others ?? []] : null,
                    // "When you next cast a spell with {x} in its mana cost this turn, … gain half x life": the x of that spell.
                    X = delayed.When is SpellCastEvent && evt is SpellCast { Item.Spell: { } castX } && after.Object(castX) is { Card.ManaCost.X: > 0 } withX ? withX.XPaid : null,
                    // "When you next … activate a loyalty ability this turn, copy that … ability": the ability that set it off.
                    Activated = matched.Activated,
                };
                // "Whenever a creature attacks this turn, put a +1/+1 counter on it": a trigger that lasts fires once for each
                // that did, as a permanent's own "whenever a creature attacks" does.
                if (delayed.Repeats && !together && matched.Others is { Count: > 0 } others)
                    for (var each = 0; each < others.Count; each++)
                        yield return new PendingTrigger(source, new TriggeredAbility(delayed.When, delayed.Effect), others[each], delayed.Controller, delayed, Bound: matched.OtherBounds?[each], Amount: matched.Amount);
            }
        }
    }

    /// <summary>Whether a trigger fires, what it's about, and (when that's a player) the object its subject's selector matched ("that land").</summary>
    /// <summary>
    /// A trigger matched against an event: what it's about, the amount of the event ("that much damage", "that many"),
    /// and, where one event is several things happening ("whenever a creature you control attacks", of a declaration
    /// of three), the other things it fires for.
    /// </summary>
    /// <summary>
    /// The damage dealt beyond what was lethal to a creature (1 from a source with deathtouch) or beyond a planeswalker's
    /// loyalty, as it stood before the damage (<see cref="Game.LethalDamage"/>).
    /// </summary>
    static int ExcessOf(DamageDealt dealt, GameState before) =>
        before.Object(dealt.Target.Object.Value) is { } hit ? Game.ExcessDamage(before, hit, dealt.Amount, dealt.Deathtouch) : 0;

    internal sealed record Matched(bool Fires, TargetRef? Subject = null, ObjectId? Bound = null, int? Amount = null, ImmutableList<TargetRef> Others = null, TargetRef? Activated = null, ImmutableList<TargetRef> Group = null)
    {
        /// <summary>What is bound for each of <see cref="Others"/>, where it isn't <see cref="Bound"/> for them all.</summary>
        public ImmutableList<ObjectId?> OtherBounds { get; init; }
    }

    internal static bool Victim(TargetRef target, PlayerId criminal, GameState state) =>
        target.IsPlayer ? target.Player != criminal
            : target.IsAbility ? state.Stack.FirstOrDefault(x => x.Id == target.Ability)?.Controller != criminal
            : state.Object(target.Object.Value) is { } obj && (obj.Zone is Zone.Battlefield or Zone.Stack ? obj.Controller != criminal : obj.Owner != criminal);

    static StackItem ItemOf(GameEvent evt) =>
        evt switch
        {
            SpellCast cast => cast.Item,
            AbilityActivated activated => activated.Item,
            Triggered triggered => triggered.Item,
            _ => null,
        };

    /// <summary>
    /// The spell or ability <paramref name="evt"/> has target something, and what became its target: all it targets as it's cast,
    /// activated or put on the stack, a copy's (Game.PutTriggersOnStack settles those it was put there with, rule 707.10c), and
    /// what a changed target is changed to.
    /// </summary>
    static (StackItem Item, ImmutableList<TargetRef> Targets) WhatTargets(GameEvent evt, GameState after, GameState before)
    {
        if (evt is TargetsChanged changed)
            return after.Stack.FirstOrDefault(x => x.Id == changed.StackId) is { } aimed
                ? (aimed, changed.Targets.Except(before?.Stack.FirstOrDefault(x => x.Id == changed.StackId)?.Targets ?? []).ToImmutableList()) : (null, []);
        return (evt is SpellCopied copied ? copied.Item : ItemOf(evt)) is { } item ? (item, item.Targets.Distinct().ToImmutableList()) : (null, []);
    }

    /// <summary>
    /// "Whenever a permanent you control becomes the target of a spell or ability": once for each of them that does, the same one
    /// targeted twice once ("whenever one or more …" once for all). It's about the spell or ability; what was targeted is bound.
    /// </summary>
    static Matched BecameTargets(ObjectEvent trigger, StackItem item, ImmutableList<TargetRef> targeted, GameObject source, GameState after, GameState before)
    {
        // (A spell targeted on the stack isn't a permanent: Leovold's "you or a permanent you control" drew a card for each
        // counterspell aimed at its controller's spells; only a trigger about spells sees them.)
        var aboutSpells = MTGRulesIR.Lowering.NodeWalker.Nodes(trigger.Subject).Any(n => n is Term { Value: "Spell" });
        var bounds = targeted.Where(x => x.IsObject && (aboutSpells || after.Object(x.Object.Value)?.Zone != Zone.Stack))
            .Select(x => (Match: Subject(trigger, x.Object.Value, source, after, before), Id: x.Object.Value)).Where(x => x.Match is { Fires: true }).Select(x => x.Match.Bound ?? x.Id).ToList();
        var by = item.Spell is { } spell ? TargetRef.Of(spell) : TargetRef.OfAbility(item.Id);
        // "Whenever a player or permanent becomes the target", "you or a permanent you control": a player among the targets; "whenever you become the target" (Dormant Gomazoa): that alone.
        var players = (trigger.Subject as PlayerSelector ?? (trigger.Subject as Union)?.Members.OfType<PlayerSelector>().FirstOrDefault()) is { } aimedAt
            ? targeted.Count(x => x.IsPlayer && PlayerIs(aimedAt, x.Player.Value, source)) : 0;
        if (bounds.Count + players == 0)
            return null;
        if (trigger.Subject is ObjectSelector { Count: Special { Kind: "OneOrMore" } })
            return new Matched(true, by, bounds[0]);
        // ("Whenever you and/or at least one permanent you control becomes the target": once for a spell, whatever it's aimed at, Leyline of Combustion.)
        if (trigger.Subject is Union { Conjunction: Connective.AndOr })
            return new Matched(true, by, bounds.Count > 0 ? bounds[0] : null);

        var all = bounds.Select(x => (ObjectId?)x).Concat(Enumerable.Repeat((ObjectId?)null, players)).ToImmutableList();
        return new Matched(true, by, all[0], Others: all.Count == 1 ? null : Enumerable.Repeat(by, all.Count - 1).ToImmutableList()) { OtherBounds = all.Count == 1 ? null : all.RemoveAt(0) };
    }

    public static readonly ImmutableHashSet<string> TargetedByKinds = ["SpellOrAbility", "Spell", "InstantOrSorcerySpell", "AuraSpell", "Ability", "ActivatedAbility", "BackupAbility"];

    /// <summary>Whether what's targeting is what "becomes the target of …" names: any spell or ability, a spell, an instant or sorcery spell, an aura spell, one an opponent controls.</summary>
    /// <summary>"When a spell or ability an opponent controls causes you to discard this card": a discard made by someone's effect, that someone fitting the trigger's "by".</summary>
    /// <summary>
    /// "Whenever you attack with creatures with total power 6 or greater" (Ugin's Mastery): the attackers' power added up, not asked of each of
    /// them; and not every creature has to attack.
    /// </summary>
    static Matched AttackedWithTotal(ObjectSelector pack, CharacteristicBound total, AttackersDeclared declared, GameObject source, GameState after)
    {
        var filter = pack.Filter with { With = pack.Filter.With.Where(x => x != total).ToList() };
        var those = declared.Attackers.Where(id => after.Object(id) is { } attacker && Filters.Matches(after, filter, attacker, source.Controller, source.Id)).ToList();
        var sum = those.Select(id => Characteristics.Of(after, after.Object(id))).Sum(x => total.Characteristics.Sum(c => c switch { "Power" => x.Power, "Toughness" => x.Toughness, _ => 0 }));
        return new Matched(those.Count > 0 && total.Value is Fixed { Value: var wanted } && Filters.Compare(sum, total.Comparison, wanted), TargetRef.Of(declared.Player), Amount: those.Count, Group: those.Select(TargetRef.Of).ToImmutableList());
    }

    static bool DiscardedBy(ObjectEvent trigger, Discarded discarded, GameObject source, GameState after)
    {
        if (trigger.By is null && trigger.ByController is null)
            return true;
        if (discarded.By is not { } by)
            return false;
        if (trigger.ByController is { } controller)
        {
            var players = Resolver.Players(after, controller.Player, source.Controller, source.Id);
            if (players.Contains(by) == controller.Negated)
                return false;
        }
        return true;
    }

    static bool TargetedBy(ObjectEvent trigger, StackItem item, GameObject source, GameState after)
    {
        var spell = item.Spell is { } id ? after.Object(id) : null;
        var kind = trigger.By switch
        {
            null or "SpellOrAbility" => true,
            "Spell" => item.Kind == StackKind.Spell,
            "InstantOrSorcerySpell" => spell is not null && (spell.Card.IsInstant || spell.Card.IsSorcery),
            "AuraSpell" => spell is not null && spell.Card.IsAura,
            "Ability" => item.Kind != StackKind.Spell,
            "ActivatedAbility" => item.Kind == StackKind.Activated,
            // "Becomes the target of a backup ability": the backup keyword's trigger (KeywordAbilities, its "#backup" target).
            "BackupAbility" => item.Kind != StackKind.Spell && item.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(n => n is ObjectSelector { Binding: "#backup" }),
            _ => false,
        };
        if (!kind)
            return false;
        // "Of a land you control named labyrinth of skophos": what the targeting spell or ability is from.
        if (trigger.Other is ObjectSelector { Filter: { } fromFilter } && !((item.Source ?? item.Spell) is { } from && (after.Object(from) ?? after.LastKnownOf(from)) is { } origin
            && Filters.Matches(after, fromFilter with { Zone = null }, origin, source.Controller, source.Id)))
            return false;
        // "Becomes the target of an ability that targets only it."
        if (trigger.Only == "OnlyTarget" && (item.Targets ?? []).Distinct().Count() != 1)
            return false;
        if (trigger.ByController is { } controller)
        {
            var players = Resolver.Players(after, controller.Player, source.Controller, source.Id);
            if (players.Contains(item.Controller) == controller.Negated)
                return false;
        }
        return true;
    }

    /// <summary>"Whenever this creature blocks or becomes blocked by a nonblack creature": each pairing in a block declaration, with the other creature as the subject.</summary>
    /// <summary>The blocks a combat-encounter trigger is about: the other creature, and the one that is the trigger's subject.</summary>
    static IEnumerable<(TargetRef Other, ObjectId Subject)> Encounters(CombatEncounterEvent encounter, GameEvent evt, GameObject source, GameState after)
    {
        if (evt is not BlockersDeclared blocks)
            yield break;
        bool IsSubject(ObjectId id) => encounter.Subject switch
        {
            Self or null => id == source.Id,
            // "Whenever enchanted creature blocks or becomes blocked by …": the one this is attached to.
            ObjectSelector { Quantifier: Quantifier.Attached } => source.AttachedTo == id,
            ObjectSelector selector => after.Object(id) is { } obj && Filters.Matches(after, selector.Filter, obj, source.Controller, source.Id),
            _ => false,
        };
        // "Becomes blocked by a creature with lesser power": lesser than the subject's, whoever's ability it is.
        bool IsOther(ObjectId id, ObjectId subject) => encounter.Other switch
        {
            null => true,
            ObjectSelector selector => after.Object(id) is { } obj && Filters.Matches(after, selector.Filter, obj, source.Controller, source.Id,
                ctx: selector.Filter?.With?.Any(x => x is RelativeCharacteristic) == true ? EffectContext.Snapshot(after, source.Controller, source.Id) with { TriggerSubject = TargetRef.Of(subject) } : null),
            _ => false,
        };
        var blocking = encounter.Encounter is "Blocks" or "BlocksOrBecomesBlockedBy";
        var blocked = encounter.Encounter is "BecomesBlockedBy" or "BlocksOrBecomesBlockedBy";
        foreach (var (blocker, attacker) in blocks.Blocks)
        {
            if (blocking && IsSubject(blocker) && IsOther(attacker, blocker))
                yield return (TargetRef.Of(attacker), blocker);
            if (blocked && IsSubject(attacker) && IsOther(blocker, attacker))
                yield return (TargetRef.Of(blocker), attacker);
        }
    }

    public static readonly ImmutableHashSet<string> EncounterKinds = ["Blocks", "BecomesBlockedBy", "BlocksOrBecomesBlockedBy"];

    /// <summary>The event "whenever a land's ability causes you to add one or more mana of the chosen color" names.</summary>
    public const string AddsManaOfTheChosenColor = "AddsManaOfTheChosenColor";
    public const string IsTappedForColorlessMana = "IsTappedForColorlessMana";

    /// <summary>
    /// The context a played or cast card is judged in when its filter needs one: a condition of it ("from anywhere other
    /// than your hand"), or other objects it's compared with ("with the same name as one of the exiled cards"); null when
    /// the filter reads nothing beyond the card and the source.
    /// </summary>
    static EffectContext JudgingPlayed(ObjectFilter filter, GameState after, GameObject source, ObjectId played) =>
        filter?.With?.Any(x => x is Satisfying || x is SharesCharacteristic { With: not (Self or null) }) == true
            ? EffectContext.Snapshot(after, source.Controller, source.Id) with { TriggerSubject = TargetRef.Of(played) }
            : null;

    /// <summary>Whether <paramref name="player"/> is who a trigger's player selector names, from <paramref name="source"/>'s controller's side.</summary>
    internal static bool PlayerIs(Selector selector, PlayerId player, GameObject source) =>
        selector switch
        {
            null => true,
            PlayerSelector { Kind: PlayerKind.You } => player == source.Controller,
            PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents or PlayerKind.EachOtherPlayer } => player != source.Controller,
            PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.AnyPlayer or PlayerKind.Players } => true,
            // "Whenever enchanted player is attacked": the player the curse is attached to.
            PlayerSelector { Kind: PlayerKind.EnchantedPlayer } => source.AttachedToPlayer == player,
            // "When the chosen player draws a card": the player chosen as this entered.
            PlayerSelector { Kind: PlayerKind.Chosen } => source.Chosen("Player") is { } picked && int.TryParse(picked, out var number) && new PlayerId(number) == player,
            _ => false,
        };

    /// <summary>
    /// "For the first time each turn" when it had happened already this turn before <paramref name="source"/> came to where it is:
    /// what it sees next is the second time, though the first it could have seen.
    /// </summary>
    static bool HappenedBeforeItCame(Event trigger, GameObject source, GameState after, GameState before)
    {
        var events = after.ThisTurnEventList;
        // (An ability a class or a leveler has only from some level on came with that level: Intermediate Chirography.)
        var came = events.FindLastIndex(x => x is ZoneMoved moved && moved.Object == source.Id
            || x is CountersChanged { Kind: "class-level" or "level", Delta: > 0 } level && level.Object == source.Id);
        return came > 0 && events.Take(came).Any(x => Match(trigger, x, source, after, before) is { Fires: true });
    }

    /// <summary>
    /// "Whenever a creature you control becomes tapped during your turn, if it's the first time that creature has become tapped this
    /// turn" (Captain America, Living Legend): once each turn for each of them, where "for the first time each turn" is once in all.
    /// </summary>
    public const string ItsFirstTimeEachTurn = "ItsFirstTimeEachTurn";

    /// <summary>Whether what set <paramref name="trigger"/> off had already happened this turn to the object it's about.</summary>
    static bool HappenedToIt(Event trigger, Matched now, GameObject source, GameState after, GameState before) =>
        now.Subject is { } subject && before is not null && before.ThisTurnEventList.Any(x => Match(trigger, x, source, after, before) is { Fires: true } earlier && earlier.Subject == subject);

    internal static Matched Match(Event trigger, GameEvent evt, GameObject source, GameState after, GameState before)
    {
        switch (trigger)
        {
            case ObjectEvent objectEvent:
            {
                // "Whenever you tap a swamp for mana", "whenever an opponent taps a mountain for mana": who tapped it.
                if (objectEvent.Actor is { } actor && evt is TappedForMana tappedBy && !PlayerIs(actor, tappedBy.Player, source))
                    return null;
                // "Whenever a creature is put into your graveyard from the battlefield", "… into an opponent's graveyard":
                // whose graveyard it is, which is the card's owner's.
                if (objectEvent.ZoneOwner is PlayerSelector whoseYard && evt is ZoneMoved { To: Zone.Graveyard } buried
                    && (after.Object(buried.Object) ?? before?.Object(buried.Object)) is { } buriedCard)
                {
                    var theirs = whoseYard.Kind switch
                    {
                        PlayerKind.You or PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents => PlayerIs(whoseYard, buriedCard.Owner, source),
                        PlayerKind.EnchantedPlayer => source.AttachedToPlayer == buriedCard.Owner,
                        _ => true,
                    };
                    if (!theirs)
                        return null;
                }
                return MatchObjectEvent(objectEvent, evt, source, after, before);
            }

            // "When this class becomes level 3": its level counters reach that level (a class starts at level 1).
            // "Whenever you expend 4": as the fourth total mana is spent to cast spells this turn (the spell's payment crosses the line).
            case NamedEvent { Kind: "Expend", Amount: Fixed { Value: var expended } } when evt is CastOptionsChosen paid && after.Object(paid.Spell) is { } castSpell && castSpell.Controller == source.Controller
                && before.Player(castSpell.Controller).ManaSpentOnSpellsThisTurn < expended && after.Player(castSpell.Controller).ManaSpentOnSpellsThisTurn >= expended:
                return new Matched(true, TargetRef.Of(castSpell.Controller));

            // "Whenever day becomes night or night becomes day": not the first day or night of the game.
            // "Whenever the ring tempts you", "whenever you choose a creature as your ring-bearer": the trigger's controller tempted.
            case NamedEvent { Kind: "RingTemptsYou" or "RingBearerChosen" } named when evt is RingTempted tempted && tempted.Player == source.Controller
                && (named.Kind == "RingTemptsYou" || tempted.Bearer is not null):
                return new Matched(true, TargetRef.Of(tempted.Player));
            // "Whenever you become the monarch": the trigger's controller took it from someone else or from no one.
            // "Whenever the final chapter ability of a saga you control triggers", "… resolves": "that saga" is the saga.
            case NamedEvent { Kind: "FinalChapterTriggers" } when evt is Triggered { Item: { FinalChapter: true, Source: { } triggeredSaga } } chapterTriggered
                && chapterTriggered.Item.Controller == source.Controller:
                return new Matched(true, TargetRef.Of(triggeredSaga));
            case NamedEvent { Kind: "FinalChapterResolves" } when evt is Resolved resolvedChapter
                && before.Stack.FirstOrDefault(x => x.Id == resolvedChapter.StackId) is { FinalChapter: true, Source: { } resolvedSaga } finalItem && finalItem.Controller == source.Controller:
                return new Matched(true, TargetRef.Of(resolvedSaga));
            case NamedEvent { Kind: "YouBecomeTheMonarch" } when evt is BecameMonarch crowned && crowned.Player == source.Controller:
                return new Matched(true, TargetRef.Of(crowned.Player));
            // "Whenever players finish voting": each vote, once all its votes are cast.
            case NamedEvent { Kind: "PlayersFinishVoting" } when evt is VotesCast { Votes.Count: > 0 }:
                return new Matched(true, TargetRef.Of(source.Controller));
            case NamedEvent { Kind: "DayNightChanged" } when evt is DayNightChanged && before.DayNight is not null && before.DayNight != after.DayNight:
                return new Matched(true);

            // "When the last ore counter is removed from this aura": a removal that leaves none of that kind.
            case NamedEvent { Kind: "LastCounterRemoved" } when evt is CountersChanged { Delta: < 0 } removed && removed.Object == source.Id
                && (before.Object(source.Id)?.CountersOf(removed.Kind) ?? 0) > 0 && (after.Object(source.Id)?.CountersOf(removed.Kind) ?? 0) == 0:
                return new Matched(true, TargetRef.Of(source.Id));

            case NamedEvent { Kind: "ClassBecomesLevel", Amount: Fixed { Value: var level } } when evt is CountersChanged { Kind: "class-level", Delta: > 0 } leveled && leveled.Object == source.Id:
                return new Matched(after.Object(source.Id)?.CountersOf("class-level") == level - 1, null);

            case PhaseEvent phase when evt is StepBegan step:
            {
                var at = phase.At;
                // "At the beginning of your next main phase": whichever main phase comes first, the second of this turn too.
                // "At end of combat" as the end of the combat phase: its last step, not its first.
                var begins = at is { Phase: "CombatPhase" or "Combat", Part: "End" } ? Step.EndCombat : Conditions.StepOf(at.Phase);
                if ((begins is not { } wanted || wanted != step.Step) && !(at is { Phase: "MainPhase", Next: true } && step.Step == Step.Main2) && !(at.Phase == "EachMainPhase" && step.Step == Step.Main2))
                    return null;
                var whose = at.Whose switch
                {
                    null => true,
                    PlayerSelector { Kind: PlayerKind.You } => step.Player == source.Controller,
                    PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents or PlayerKind.EachOtherPlayer } => step.Player != source.Controller,
                    PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.AnyPlayer or PlayerKind.Players } => true,
                    // "At the beginning of their next upkeep": the player it was set up for (Interpreter, Delayed).
                    PinnedTargets own => own.Refs.Any(x => x.IsPlayer && x.Player == step.Player),
                    // "At the beginning of the monarch's end step."
                    PlayerSelector { Kind: PlayerKind.Monarch } => after.Monarch == step.Player,
                    // "At the beginning of enchanted player's upkeep": a curse's player.
                    PlayerSelector { Kind: PlayerKind.EnchantedPlayer } => source.AttachedToPlayer == step.Player,
                    // "At the beginning of the end step": the end step of whoever's turn it is.
                    PlayerSelector { Kind: PlayerKind.ThatPlayer } => true,
                    // "At the beginning of the upkeep of enchanted creature's controller": that player's; "… of the chosen player's upkeep".
                    PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf or PlayerKind.Chosen } named => Resolver.Players(named, EffectContext.Snapshot(after, source.Controller, source.Id)).Contains(step.Player),
                    _ => false,
                };
                return new Matched(whose, TargetRef.Of(step.Player));
            }

            // "Whenever you cast or copy an instant or sorcery spell": the copy counts as the cast does.
            // "Whenever you copy a spell": the copy only.
            case SpellCastEvent cast when evt is SpellCast && cast.CopyOnly != true || (cast.OrCopy || cast.CopyOnly == true) && evt is SpellCopied:
            {
                var castItem = evt is SpellCast { Item: var wasCast } ? wasCast : ((SpellCopied)evt).Item;
                var caster = cast.Caster switch
                {
                    null => true,
                    PlayerSelector { Kind: PlayerKind.You } => castItem.Controller == source.Controller,
                    PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent } => castItem.Controller != source.Controller,
                    // "Whenever enchanted player casts a spell": the player the curse is attached to.
                    PlayerSelector { Kind: PlayerKind.EnchantedPlayer } => castItem.Controller == source.AttachedToPlayer,
                    // "Whenever the chosen player casts a spell" (Sewer Nemesis).
                    PlayerSelector { Kind: PlayerKind.Chosen } chosen => PlayerIs(chosen, castItem.Controller, source),
                    PlayerSelector => true,
                    _ => false,
                };
                if (!caster || castItem.Spell is not { } spellId || after.Object(spellId) is not { } spell)
                    return null;
                // "When you cast this spell": that spell only (not every spell its controller casts with it on the battlefield).
                if (cast.Spell is Self && spellId != source.Id)
                    return null;
                // "An equipment spell or a spell that targets a creature you control": either of them.
                var filters = cast.Spell switch
                {
                    ObjectSelector selector => [selector.Filter],
                    Union either => either.Members.OfType<ObjectSelector>().Select(x => x.Filter).ToList(),
                    _ => new List<ObjectFilter>(),
                };
                // "Whenever you cast a spell from anywhere other than your hand": a condition of the spell ("it") is judged
                // about that spell, which needs a context to be judged in.
                // "Whenever an opponent casts a spell with the same name as a card exiled with this enchantment": the cards it's
                // compared with are found in that context too.
                if (filters.Count > 0 && !filters.Any(filter => filter is null || Filters.Matches(after, filter with { Zone = null }, spell, source.Controller, source.Id,
                    // "The first otter spell other than {this} you've cast this turn" (Alania, Divergent Storm): itself neither sets it off nor counts as one before.
                    cast.Spell is ObjectSelector { Other: true } ? source.Id : null, ctx: JudgingPlayed(filter, after, source, spellId))))
                    return null;
                // "Whenever you cast an instant or sorcery spell while this enchantment has two or more quest counters on it".
                if (cast.While is { } meanwhile && Conditions.Evaluate(meanwhile, EffectContext.Snapshot(after, source.Controller, source.Id) with { Subject = TargetRef.Of(spellId) }) != true)
                    return null;
                // "A spell with mana value equal to the number of doom counters on this enchantment, … deals that much damage" (Imminent
                // Doom): the number as of now, which is the spell's, whatever is on the enchantment when the ability resolves.
                var equals = filters.Any(filter => filter?.With?.Any(x => x is CharacteristicBound { Characteristics: ["ManaValue"], Comparison: Comparison.Equal, Value: CountOf }) == true);
                var aimed = AimedAt(filters, castItem, after, source);
                // "A spell that targets one or more creatures or Vehicles you control, put that many +1/+1 counters" (Arcee, Acrobatic Coupe): how many of them.
                var several = filters.Any(filter => filter?.With?.Any(x => x is Targeting { Count: "OneOrMore" }) == true);
                return new Matched(true, TargetRef.Of(spellId), Amount: equals ? spell.ManaValue : several ? aimed?.Count : null, Group: aimed);
            }

            // "Whenever you're dealt damage": "that many" is the damage.
            case PlayerEvent { Event: "PlaysALandOrCastsASpell" } playsOrCasts when evt is LandPlayed landOrCast:
                return new Matched(PlayerIs(playsOrCasts.Player, landOrCast.Player, source), TargetRef.Of(landOrCast.Land));

            case PlayerEvent { Event: "PlaysALandOrCastsASpell" } castsOrPlays when evt is SpellCast { Item: var castItem }:
                return new Matched(PlayerIs(castsOrPlays.Player, castItem.Controller, source), castItem.Spell is { } castSpellId ? TargetRef.Of(castSpellId) : TargetRef.Of(castItem.Controller));

            // "Whenever you play a land or cast a spell from anywhere other than your hand".
            case PlayerEvent { Event: "PlaysALandOrCastsASpellNotFromHand" } elsewhere when evt is LandPlayed { From: not Zone.Hand } landElsewhere:
                return new Matched(PlayerIs(elsewhere.Player, landElsewhere.Player, source), TargetRef.Of(landElsewhere.Land));
            case PlayerEvent { Event: "PlaysALandOrCastsASpellNotFromHand" } castElsewhere when evt is SpellCast { Item: { Spell: { } spellElsewhere } elsewhereItem }
                && after.Object(spellElsewhere) is { } castCard && !castCard.WasCastWith("FromHand"):
                return new Matched(PlayerIs(castElsewhere.Player, elsewhereItem.Controller, source), TargetRef.Of(spellElsewhere));

            case PlayerEvent { Event: "PlaysALand" } plays when evt is LandPlayed land:
                return new Matched(PlayerIs(plays.Player, land.Player, source), TargetRef.Of(land.Land));

            // "Whenever you play a land from exile" (Pia Nalaar, Consul of Revival; Rocco, Street Chef; Gwen Stacy): a land is
            // played, never cast, so its "from" is where the play came from; the rest of the filter judges the land.
            case PlayerAction { Action: "Played", What: ObjectSelector { Filter: { } playedFilter } } playedFrom when evt is LandPlayed fromZone
                && after.Object(fromZone.Land) is { } playedLand:
            {
                var zones = playedFilter.With?.OfType<CastFrom>().Select(x => x.Zone?.Zone).ToList() ?? [];
                var rest = playedFilter with { With = playedFilter.With?.Where(x => x is not CastFrom).ToList() };
                var fromOk = zones.All(z => z == fromZone.From.ToString() || z == "GraveyardsOrExile" && fromZone.From is Zone.Graveyard or Zone.Exile
                    || z == "AnywhereButHand" && fromZone.From != Zone.Hand);
                return new Matched(PlayerIs(playedFrom.Player, fromZone.Player, source) && fromOk
                    && Filters.Matches(after, rest with { Zone = null }, playedLand, source.Controller, source.Id), TargetRef.Of(fromZone.Land));
            }

            case PlayerEvent { Event: "IsDealtNoncombatDamage" } burned when evt is DamageDealt { Target.IsPlayer: true, Combat: false } noncombat:
                return new Matched(PlayerIs(burned.Player, noncombat.Target.Player.Value, source), noncombat.Target, Amount: noncombat.Amount);

            case PlayerEvent { Event: "Surveils" } surveils when evt is Scryed { Surveil: true } surveilled:
                return new Matched(PlayerIs(surveils.Player, surveilled.Player, source), TargetRef.Of(surveilled.Player));

            case PlayerEvent { Event: "CyclesAnotherCard" } cyclesAnother when evt is AbilityActivated { Item: { Costs: { } cycleCosts, Source: { } cycledCard } } cycledOther && cycleCosts.Any(x => x is DiscardThis { Cycling: true }) && cycledCard != source.Id:
                return new Matched(PlayerIs(cyclesAnother.Player, cycledOther.Item.Controller, source), TargetRef.Of(cycledOther.Item.Controller));

            case PlayerEvent { Event: "IsDealtDamage" } hurt when evt is DamageDealt { Target.IsPlayer: true } blow:
                return new Matched(PlayerIs(hurt.Player, blow.Target.Player.Value, source), blow.Target, Amount: blow.Amount);

            case PlayerEvent { Event: "Attacks" } attacks when evt is AttackersDeclared { Attackers.Count: > 0 } declared:
                return new Matched(PlayerIs(attacks.Player, declared.Player, source), TargetRef.Of(declared.Player), Amount: declared.Attackers.Count);

            // "Whenever you attack a player": one or more creatures attack a player; "that player" is the one attacked.
            case PlayerEvent { Event: "AttacksAPlayer" } attacksPlayer when evt is AttackersDeclared { Attackers.Count: > 0 } declaredAtPlayer:
            {
                var attackedPlayer = declaredAtPlayer.Attackers.Select(id => Game.AttackTargetOf(after, after.Object(id))).FirstOrDefault(x => x is { IsPlayer: true });
                return attackedPlayer is { } defender && PlayerIs(attacksPlayer.Player, declaredAtPlayer.Player, source)
                    ? new Matched(true, defender, Amount: declaredAtPlayer.Attackers.Count) : null;
            }

            // "Whenever an opponent attacks you": one or more of their creatures attack the trigger's controller; "that player" is
            // the one attacking.
            case PlayerEvent { Event: "AttacksYou" or "AttacksYouWithTwoOrMoreCreatures" } attacksYou when evt is AttackersDeclared { Attackers.Count: > 0 } declaredAtYou:
            {
                var atYou = declaredAtYou.Attackers.Count(id => Game.AttackTargetOf(after, after.Object(id)) is { IsPlayer: true, Player: { } attacked } && attacked == source.Controller);
                // "Attacks you with two or more creatures": attackers aimed at a planeswalker don't count.
                return atYou >= (attacksYou.Event == "AttacksYou" ? 1 : 2) && PlayerIs(attacksYou.Player, declaredAtYou.Player, source)
                    ? new Matched(true, TargetRef.Of(declaredAtYou.Player), Amount: atYou) : null;
            }

            // "Whenever one or more creatures an opponent controls attack you and aren't blocked": once for them all, as blockers are declared.
            case PlayerEvent { Event: "AttacksYouAndIsntBlocked" } unblocked when evt is BlockersDeclared blocks:
            {
                var past = after.Battlefield.Where(x => x.Attacking && !blocks.Blocks.Any(b => b.Attacker == x.Id)
                    && Game.AttackTargetOf(after, x) is { IsPlayer: true, Player: { } attacked } && attacked == source.Controller).ToList();
                return past.Count > 0 && PlayerIs(unblocked.Player, past[0].Controller, source) ? new Matched(true, TargetRef.Of(past[0].Controller), Amount: past.Count) : null;
            }

            // "Whenever a player attacks one of your opponents": one or more creatures attack an opponent of the trigger's
            // controller; "that opponent" is the one attacked, "that attacking player" whose turn it is.
            case PlayerEvent { Event: "AttacksOneOfYourOpponents" } attacksOpponent when evt is AttackersDeclared { Attackers.Count: > 0 } declaredAtOpponent:
            {
                var attackedOpponent = declaredAtOpponent.Attackers.Select(id => Game.AttackTargetOf(after, after.Object(id)))
                    .FirstOrDefault(x => x is { IsPlayer: true, Player: { } attackedOne } && attackedOne != source.Controller);
                return attackedOpponent is { } opponent && PlayerIs(attacksOpponent.Player, declaredAtOpponent.Player, source)
                    ? new Matched(true, opponent, Amount: declaredAtOpponent.Attackers.Count) : null;
            }

            // "Whenever enchanted player is attacked", "whenever a player attacks enchanted player with one or more creatures":
            // one or more creatures attack that player; "that player" is the one attacked.
            case PlayerEvent { Event: "IsAttacked" } isAttacked when evt is AttackersDeclared { Attackers.Count: > 0 } declaredAgainst:
            {
                var attacked = declaredAgainst.Attackers.Select(id => Game.AttackTargetOf(after, after.Object(id)))
                    .FirstOrDefault(x => x is { IsPlayer: true, Player: { } attackedOne } && PlayerIs(isAttacked.Player, attackedOne, source));
                return attacked is { } victim ? new Matched(true, victim) : null;
            }

            case PlayerEvent { Event: "DiscardsACard" or "DiscardsOneOrMoreCards" or "CyclesOrDiscardsACard" } discards when evt is Discarded discarded:
                // One event for each card; "whenever you discard one or more cards" is made one trigger of them after (Game).
                return new Matched(PlayerIs(discards.Player, discarded.Player, source) && (discards.Event != "CyclesOrDiscardsACard" || discarded.Card != source.Id), TargetRef.Of(discarded.Player), Bound: discarded.Card, Amount: 1);

            // ("Cycle or discard": cycling discards the card, and that discard is the one event; Horror of the Broken Lands
            // triggered twice for each card cycled.)
            case PlayerEvent { Event: "CyclesACard" } cycles when evt is AbilityActivated { Item.Costs: { } costs } cycled && costs.Any(x => x is DiscardThis { Cycling: true }):
                return new Matched(PlayerIs(cycles.Player, cycled.Item.Controller, source), TargetRef.Of(cycled.Item.Controller));

            // "Whenever you activate an exhaust ability".
            case PlayerEvent { Event: "ActivatesExhaustAbility" } exhausts when evt is AbilityActivated { Item: { Kind: StackKind.Activated, Source: { } exhausted, AbilityIndex: >= 0 and var exhaustedAt } exhaustItem }
                && (after.Object(exhausted) ?? before.Object(exhausted)) is { } exhauster && Characteristics.AbilitiesOf(after, exhauster).ElementAtOrDefault(exhaustedAt + 1) is ActivationLimits exhaustLimits
                && exhaustLimits.Timings.Any(x => x.Kind == "Exhaust"):
                return new Matched(PlayerIs(exhausts.Player, exhaustItem.Controller, source), TargetRef.Of(exhaustItem.Controller));

            case PlayerEvent { Event: "DrawsFirstCardEachTurn" } firstDraw when evt is Drew { Card: not null } opening:
                return new Matched(PlayerIs(firstDraw.Player, opening.Player, source) && after.ThisTurnEventList.OfType<Drew>().Count(x => x.Player == opening.Player && x.Card is not null) == 1, TargetRef.Of(opening.Player));

            // "Whenever you draw your first card during each of your draw steps": the first since their own draw step began, in it.
            case PlayerEvent { Event: "DrawsFirstCardInDrawStep" } drawStep when evt is Drew { Card: not null } stepDraw:
            {
                // (Steps begin in the game's whole course, not the turn's.)
                var events = after.GameEventList;
                var drawnInStep = 0;
                StepBegan began = null;
                for (var i = events.Count - 1; i >= 0 && began is null; i--)
                    if (events[i] is StepBegan step)
                        began = step;
                    else if (events[i] is Drew { Card: not null } earlier && earlier.Player == stepDraw.Player)
                        drawnInStep++;
                return new Matched(PlayerIs(drawStep.Player, stepDraw.Player, source) && began is { Step: Step.Draw } && began.Player == stepDraw.Player
                    && drawnInStep == 1, TargetRef.Of(stepDraw.Player));
            }

            // "A player draws their second card during their turn": check the drawing player against the active player.
            case PlayerEvent { Event: "DrawsSecondCardEachTurn" or "DrawsSecondCardDuringTheirTurn" } second when evt is Drew { Card: not null } drew
                && (second.Event == "DrawsSecondCardEachTurn" || drew.Player == after.ActivePlayer):
                return new Matched(PlayerIs(second.Player, drew.Player, source) && after.ThisTurnEventList.OfType<Drew>().Count(x => x.Player == drew.Player && x.Card is not null) == 2, TargetRef.Of(drew.Player));

            // "Whenever you draw your fifth card each turn."
            case PlayerEvent { Event: "DrawsFifthCardEachTurn" } fifth when evt is Drew { Card: not null } drew:
                return new Matched(PlayerIs(fifth.Player, drew.Player, source) && after.ThisTurnEventList.OfType<Drew>().Count(x => x.Player == drew.Player && x.Card is not null) == 5, TargetRef.Of(drew.Player));

            // "A player casts their second spell during their turn": count only that player's casts, excluding copies.
            case PlayerEvent { Event: "CastsSecondSpellDuringTheirTurn" } secondSpell when evt is SpellCast { Item.Controller: var castingPlayer }
                && castingPlayer == after.ActivePlayer:
                return new Matched(PlayerIs(secondSpell.Player, castingPlayer, source)
                    && after.Player(castingPlayer).SpellsCastThisTurn == 2, TargetRef.Of(castingPlayer));

            case PlayerEvent { Event: "SacrificesAnotherPermanent" } sacrifices when evt is Sacrificed sacrificed:
                return new Matched(PlayerIs(sacrifices.Player, sacrificed.Player, source) && sacrificed.Object != source.Id, TargetRef.Of(sacrificed.Object));

            // "Whenever you commit a crime": a spell, an activated or a triggered ability of theirs targets an opponent, or
            // something an opponent controls (or owns, in a graveyard).
            case PlayerEvent { Event: "CommitsACrime" } crime when ItemOf(evt) is { } criminal && criminal.Targets.Any(x => Victim(x, criminal.Controller, after)):
                return new Matched(PlayerIs(crime.Player, criminal.Controller, source), TargetRef.Of(criminal.Controller));

            // "Whenever a player kicks a spell": a spell cast with its kicker paid.
            case PlayerEvent { Event: "KicksASpell" } kicks when evt is SpellCast { Item.Spell: { } kickedId } kickedCast && after.Object(kickedId)?.WasCastWith("Kicked") == true:
                return new Matched(PlayerIs(kicks.Player, kickedCast.Item.Controller, source), TargetRef.Of(kickedCast.Item.Controller));

            // "Whenever you roll one or more dice": the roll of one effect, however many dice it was.
            case PlayerEvent { Event: "RollsOneOrMoreDice" } rolls when evt is ChoiceMade { Prompt: { Length: > 1 } die } rolled && die[0] == 'd' && char.IsDigit(die[1]):
                return new Matched(PlayerIs(rolls.Player, rolled.Player, source), TargetRef.Of(rolled.Player));
            // "Whenever you discard one or more cards at random, select one or more targets at random, …, or roll one or more dice" (Game.TakesAChance).
            case PlayerEvent { Event: Game.Chance } chances when evt is ChoiceMade { Prompt: Game.Chance } chanced:
                return new Matched(PlayerIs(chances.Player, chanced.Player, source), TargetRef.Of(chanced.Player));
            case PlayerEvent { Event: "RollsTheHighestNaturalResult" } highest when evt is ChoiceMade { Prompt: Interpreter.HighestNaturalResult } rolledHighest:
                return new Matched(PlayerIs(highest.Player, rolledHighest.Player, source), TargetRef.Of(rolledHighest.Player));
            case PlayerEvent { Event: "RollsANatural20" } nat20 when evt is ChoiceMade { Prompt: "d20", Choice: "20" } rolled20:
                return new Matched(PlayerIs(nat20.Player, rolled20.Player, source), TargetRef.Of(rolled20.Player));
            case PlayerEvent { Event: "ActivatesLoyaltyAbilityRemovingTwoOrMore" } loy2 when evt is AbilityActivated { Item: { Kind: StackKind.Activated, Source: { } loySrc, AbilityIndex: >= 0 and var loyIdx } loyItem }
                && (after.Object(loySrc) ?? before.Object(loySrc)) is { } walker
                && Characteristics.AbilitiesOf(after, walker).ElementAtOrDefault(loyIdx) is LoyaltyAbility loyAb
                && (loyAb.Change is Fixed { Value: <= -2 } || loyAb.Change is Negated { Of: Variable } && loyItem.X >= 2):
                return new Matched(PlayerIs(loy2.Player, loyItem.Controller, source), TargetRef.Of(loyItem.Controller));

            case PlayerEvent { Event: "WinsACoinFlip" or "LosesACoinFlip" } flips when evt is ChoiceMade { Prompt: "flip" } flipped && flipped.Choice == (flips.Event == "WinsACoinFlip" ? "won" : "lost"):
                return new Matched(PlayerIs(flips.Player, flipped.Player, source), TargetRef.Of(flipped.Player));

            // "Whenever you activate a boast ability."
            case PlayerEvent { Event: "ActivatesBoastAbility" } boasts when evt is AbilityActivated { Item: { Kind: StackKind.Activated, Source: { } boasted, AbilityIndex: >= 0 and var boastedAt } boastItem }
                && (after.Object(boasted) ?? before.Object(boasted)) is { } boaster && Characteristics.AbilitiesOf(after, boaster).ElementAtOrDefault(boastedAt + 1) is ActivationLimits boastLimits
                && boastLimits.Timings.Any(x => x.Kind == "Boast"):
                return new Matched(PlayerIs(boasts.Player, boastItem.Controller, source), TargetRef.Of(boastItem.Controller));

            // "Whenever you give a gift": the promised gift given as the spell starts to resolve.
            case PlayerEvent { Event: "GivesAGift" } gives when evt is KeywordActionTaken { Keyword: "GiftGiven" } given:
                return new Matched(PlayerIs(gives.Player, given.Player, source), TargetRef.Of(given.Player));

            // "Whenever an opponent gains control of a permanent from you."
            case PlayerEvent { Event: "GainsControlOfAPermanentFromYou" } takes when evt is ControlChanged taken && before?.Object(taken.Object) is { Zone: Zone.Battlefield } wasMine
                && wasMine.Controller == source.Controller && taken.Controller != source.Controller:
                return new Matched(PlayerIs(takes.Player, taken.Controller, source), TargetRef.Of(taken.Controller));

            // "When this card becomes plotted."
            case EffectEvent { Effect: BecomesAspect { Objects: null or Self, Aspects: [{ Value: "Plotted" }] } } when evt is ChoiceRecorded { Kind: "PlottedTurn" } becamePlotted:
                return new Matched(becamePlotted.Object == source.Id, TargetRef.Of(source.Id));

            // "Whenever you solve a case": the case recorded as solved.
            case PlayerEvent { Event: "SolvesACase" } solves when evt is ChoiceRecorded { Kind: "Solved" } solved && after.Object(solved.Object) is { } solvedCase:
                return new Matched(PlayerIs(solves.Player, solvedCase.Controller, source), TargetRef.Of(solvedCase.Controller));

            // "Whenever you clash and win."
            case PlayerEvent { Event: "ClashesAndWins" } clashes when evt is KeywordActionTaken { Keyword: "ClashWon" } won:
                return new Matched(PlayerIs(clashes.Player, won.Player, source), TargetRef.Of(won.Player));

            // "Whenever a spell or ability causes its controller to shuffle their library" (Widespread Panic).
            case PlayerEvent { Event: "CausesOwnShuffle" } own when evt is LibraryShuffled { EffectOf: { } causer } caused:
                return new Matched(causer == caused.Player && PlayerIs(own.Player, causer, source), TargetRef.Of(causer));

            case PlayerEvent { Event: "ShufflesLibrary" } shuffles when evt is LibraryShuffled shuffled:
                return new Matched(PlayerIs(shuffles.Player, shuffled.Player, source), TargetRef.Of(shuffled.Player));

            case PlayerEvent { Event: "SearchesLibrary" } searches when evt is LibrarySearched searched:
                return new Matched(PlayerIs(searches.Player, searched.Player, source), TargetRef.Of(searched.Player));

            case PlayerEvent { Event: "DrawsThirdCardEachTurn" } third when evt is Drew { Card: not null } drawn:
                return new Matched(PlayerIs(third.Player, drawn.Player, source) && after.ThisTurnEventList.OfType<Drew>().Count(x => x.Player == drawn.Player && x.Card is not null) == 3, TargetRef.Of(drawn.Player));

            // "Whenever you turn a permanent face up, put a +1/+1 counter on it": the permanent is what the ability is about.
            case PlayerEvent { Event: "TurnsAPermanentFaceUp" } turns when evt is TurnedFace { FaceDown: false } turned && after.Object(turned.Object) is { Zone: Zone.Battlefield } shown:
                return new Matched(PlayerIs(turns.Player, shown.Controller, source), TargetRef.Of(turned.Object));

            // "Whenever you pay life, put that many blood counters on this enchantment."
            case PlayerEvent { Event: "PaysLife" } pays when evt is LifeChanged { Reason: "cost", Delta: < 0 } paid:
                return new Matched(PlayerIs(pays.Player, paid.Player, source), TargetRef.Of(paid.Player), Amount: -paid.Delta);

            // "Whenever you waterbend, earthbend, firebend, or airbend": any of the four.
            // "Whenever a spell or ability is put onto the stack, if it has a single target": cast, activated or triggered, one target
            // (the condition read as it triggers, so an ability without a target, this one's own, doesn't), the item bound as "that ability".
            case PlayerEvent { Event: "PutsASpellOrAbilityWithASingleTargetOntoTheStack" } stacked when ItemOf(evt) is { Targets: [_] } item:
                return new Matched(PlayerIs(stacked.Player, item.Controller, source), TargetRef.Of(item.Controller), Activated: TargetRef.OfAbility(item.Id));
            // "Whenever a player chooses one or more targets": a spell or ability put onto the stack with targets.
            case PlayerEvent { Event: "ChoosesOneOrMoreTargets" } chooses when ItemOf(evt) is { Targets.Count: > 0 } aimed:
                return new Matched(PlayerIs(chooses.Player, aimed.Controller, source), TargetRef.Of(aimed.Controller), Activated: TargetRef.OfAbility(aimed.Id));

            case PlayerEvent { Event: "Bends" } bends when evt is KeywordActionTaken { Keyword: "Waterbend" or "Earthbend" or "Firebend" or "Airbend" } bent:
                return new Matched(PlayerIs(bends.Player, bent.Player, source), TargetRef.Of(bent.Player));

            case PlayerEvent { Event: "Investigates" } investigates when evt is KeywordActionTaken { Keyword: "Investigate" } investigated:
                return new Matched(PlayerIs(investigates.Player, investigated.Player, source), TargetRef.Of(investigated.Player));

            // "Whenever you manifest dread, put a card you put into your graveyard this way into your hand": that card is the subject.
            case PlayerEvent { Event: "ManifestsDread" } dreads when evt is KeywordActionTaken { Keyword: "ManifestDread" } dreaded:
                return new Matched(PlayerIs(dreads.Player, dreaded.Player, source), dreaded.Other is { } milled ? TargetRef.Of(milled) : TargetRef.Of(dreaded.Player));

            case PlayerEvent { Event: "BecomesTheMonarch" } monarch when evt is BecameMonarch crownedNow:
                return new Matched(PlayerIs(monarch.Player, crownedNow.Player, source), TargetRef.Of(crownedNow.Player));

            case PlayerEvent { Event: "Discovers" } discovers when evt is KeywordActionTaken { Keyword: "Discover" } discovered:
                return new Matched(PlayerIs(discovers.Player, discovered.Player, source), TargetRef.Of(discovered.Player), Amount: discovered.Amount);

            case PlayerEvent { Event: "InstantOrSorceryTargetingSingleCreatureDealsDamage" } imodane when evt is DamageDealt { SingleCreatureTargetSpell: true, Source: { } dmgSrc } singleDmg
                && (after.Object(dmgSrc) ?? after.LastKnownOf(dmgSrc)) is { } srcSpell:
                return new Matched(PlayerIs(imodane.Player, srcSpell.Controller, source), TargetRef.Of(srcSpell.Controller), Amount: singleDmg.Amount);

            // "Whenever you scry, … for each card looked at while scrying this way": "that many" is the cards looked at.
            case PlayerEvent { Event: "Scries" } onlyScries when evt is Scryed { Surveil: false } scried:
                return new Matched(PlayerIs(onlyScries.Player, scried.Player, source), TargetRef.Of(scried.Player), Amount: scried.Top.Count + scried.Bottom.Count);

            case PlayerEvent { Event: "PutsCardsOnBottomWhileScrying" } bottomed when evt is Scryed { Surveil: false, Bottom.Count: > 0 } scryBottom:
                return new Matched(PlayerIs(bottomed.Player, scryBottom.Player, source), TargetRef.Of(scryBottom.Player), Amount: scryBottom.Bottom.Count);

            // "Whenever damage that would be dealt to you is prevented, put that many …": that many is what was prevented.
            case PlayerEvent { Event: "HasDamagePrevented" } spared when evt is DamagePrevented { Target.Player: { } sparedPlayer, Amount: > 0 } prevention:
                return new Matched(PlayerIs(spared.Player, sparedPlayer, source), TargetRef.Of(sparedPlayer), Amount: prevention.Amount);

            // "Whenever you get one or more {E}."
            case PlayerEvent { Event: "GetsEnergy" } gets when evt is EnergyChanged { Delta: > 0 } energy:
                return new Matched(PlayerIs(gets.Player, energy.Player, source), TargetRef.Of(energy.Player), Amount: energy.Delta);

            case PlayerEvent { Event: "IsDealtCombatDamage" } struck when evt is DamageDealt { Target.IsPlayer: true, Combat: true } strike:
                return new Matched(PlayerIs(struck.Player, strike.Target.Player.Value, source), strike.Target, Amount: strike.Amount);

            // "Whenever you face a dilemma" (Seven of Nine): one or more modes chosen.
            case PlayerEvent { Event: "FacesADilemma" } faces when evt is ModesChosen { Modes.Count: > 0 } dilemma:
                return new Matched(PlayerIs(faces.Player, dilemma.Player, source), TargetRef.Of(dilemma.Player));

            case PlayerEvent { Event: "ScriesOrSurveils" } scries when evt is Scryed scryed:
                return new Matched(PlayerIs(scries.Player, scryed.Player, source), TargetRef.Of(scryed.Player));

            // "When you discard a card this way", "when you exile a nonland card this way": a reflexive trigger, read as the card
            // discarded or exiled while an ability of this source is resolving (the one that did it), if it fits the filter.
            case PlayerAction { Action: "Discard", FromHand: false } discardedThisWay when evt is Discarded thisWay && after.Stack.LastOrDefault() is { } resolving && resolving.Source == source.Id
                && PlayerIs(discardedThisWay.Player, thisWay.Player, source) && (discardedThisWay.What is not ObjectSelector { Filter: { } wanted } || after.Object(thisWay.Card) is { } discardedCard && Filters.Matches(after, wanted with { Zone = null }, discardedCard, source.Controller, source.Id)):
                return new Matched(true, TargetRef.Of(thisWay.Card));
            // "Whenever you reveal a creature card this way": a card this permanent's "reveal the first card you draw" showed.
            case PlayerAction { Action: "Reveal", FromHand: false } revealedThisWay when evt is Revealed { By: { } revealer, To: null } shown && revealer == source.Id
                && shown.Objects.Where(x => revealedThisWay.What is not ObjectSelector { Filter: { } wantedReveal } || after.Object(x) is { } revealedCard && Filters.Matches(after, wantedReveal with { Zone = null }, revealedCard, source.Controller, source.Id)).Select(x => (ObjectId?)x).FirstOrDefault() is { } revealedId:
                return new Matched(true, TargetRef.Of(revealedId));
            case PlayerAction { Action: "Exile", FromHand: false } exiledThisWay when evt is ZoneMoved { To: Zone.Exile } moved && after.Stack.LastOrDefault() is { } exiling && exiling.Source == source.Id
                && PlayerIs(exiledThisWay.Player, exiling.Controller, source) && (exiledThisWay.What is not ObjectSelector { Filter: { } wantedCard } || after.Object(moved.Object) is { } exiledCard && Filters.Matches(after, wantedCard with { Zone = null }, exiledCard, source.Controller, source.Id)):
                return new Matched(true, TargetRef.Of(moved.Object));

            // "When you unlock this door": the door this trigger is printed on.
            case NamedEvent { Kind: "UnlockThisDoor" } when evt is DoorUnlocked unlocked && unlocked.Room == source.Id
                && Game.OnFace(unlocked.Back ? (source.Transformed ? source.Card : source.Card.Back) : (source.Transformed ? source.FrontFace : source.Card), trigger):
                return new Matched(true, TargetRef.Of(source.Id));

            case PlayerEvent { Event: "FullyUnlocksARoom" } fully when evt is DoorUnlocked { Fully: true } opened:
                return new Matched(PlayerIs(fully.Player, opened.Player, source), TargetRef.Of(opened.Room));

            case PlayerEvent { Event: "CompletesADungeon" } completes when evt is DungeonCompleted completed:
                return new Matched(PlayerIs(completes.Player, completed.Player, source), TargetRef.Of(completed.Player));

            case PlayerEvent playerEvent when evt is LifeChanged life:
            {
                var fits = playerEvent.Event switch
                {
                    "GainsLife" => life.Delta > 0,
                    "LosesLife" => life.Delta < 0,
                    "GainsOrLosesLife" => life.Delta != 0,
                    _ => false,
                };
                if (!fits)
                    return null;
                var who = playerEvent.Player switch
                {
                    PlayerSelector { Kind: PlayerKind.You } => life.Player == source.Controller,
                    PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent } => life.Player != source.Controller,
                    _ => true,
                };
                // "Whenever you gain life, target opponent loses that much life": the life gained or lost is the event's amount.
                return new Matched(who, TargetRef.Of(life.Player), Amount: Math.Abs(life.Delta));
            }

            case PlayerAction { Action: "AttackedWith" } attacked when evt is AttackersDeclared declared:
            {
                if (!PlayerIs(attacked.Player, declared.Player, source))
                    return null;
                if (attacked.What is ObjectSelector { Filter.With: { } narrowing } pack && narrowing.OfType<CharacteristicBound>().FirstOrDefault(x => x.Total) is { } total)
                    return AttackedWithTotal(pack, total, declared, source, after);
                var those = declared.Attackers.Where(id => attacked.What is not ObjectSelector selector || after.Object(id) is { } attacker && Filters.Matches(after, selector.Filter, attacker, source.Controller, source.Id))
                    .Select(TargetRef.Of).ToImmutableList();
                var count = those.Count;
                // ("With exactly two creatures": that many and no more.)
                var wanted = attacked.What is ObjectSelector { Count: Bound bound } && bound.Value is Fixed least ? (bound.Comparison, least.Value)
                    : attacked.What is ObjectSelector { Count: Fixed { Value: var exactly } } ? (Comparison.Equal, exactly) : (Comparison.GreaterOrEqual, 1);
                // "Whenever all non-Wall creatures you control attack" (Mob Mentality): none of them left at home.
                var everyOne = attacked.What is not ObjectSelector { Quantifier: Quantifier.All, Count: null } all
                    || after.Battlefield.Where(x => Filters.Matches(after, all.Filter, x, source.Controller, source.Id)).All(x => declared.Attackers.Contains(x.Id));
                // "Whenever you attack a player or planeswalker with one or more …" (Rigo, Streetwise Mentor), "whenever an opponent attacks a
                // planeswalker you control with …" (Oath of Kaya): once for each that is attacked so.
                if (attacked.What is ObjectSelector { Filter.With: { } whom } && whom.OfType<InCombatWith>().Any(x => (x.Other is Union { Members: { } either } ? either : [x.Other]).Any(y => y is ObjectSelector { Quantifier: Quantifier.Any })))
                {
                    var each = those.GroupBy(x => Game.AttackTargetOf(after, after.Object(x.Object.Value))).Select(x => x.Count()).Where(x => Filters.Compare(x, wanted.Item1, wanted.Item2)).ToList();
                    return new Matched(each.Count > 0, TargetRef.Of(declared.Player), Amount: each.FirstOrDefault(), Others: [.. each.Skip(1).Select(_ => TargetRef.Of(declared.Player))], Group: those);
                }
                return new Matched(everyOne && Filters.Compare(count, wanted.Item1, wanted.Item2), TargetRef.Of(declared.Player), Amount: count, Group: those);
            }

            // "When this creature's echo cost is paid": echo's upkeep trigger marks it paid (KeywordAbilities, "Echo").
            case PlayerAction { Action: "PayKeywordCost", What: Self } when evt is CountersChanged { Kind: "echo-paid", Delta: > 0 } echoed && echoed.Object == source.Id:
                return new Matched(true, TargetRef.Of(source.Controller));

            // "Whenever you … activate an ability of a card in your graveyard" (Neerdiv, Devious Diver).
            case PlayerAction { Action: "ActivateInYourGraveyard" } from when evt is AbilityActivated { InGraveyard: true } buried:
                return PlayerIs(from.Player, buried.Item.Controller, source) ? new Matched(true, TargetRef.Of(buried.Item.Controller)) : null;

            // "Whenever you activate an ability of a creature" (Elrond, Moon-Reader): a mana ability is one too, where the card doesn't leave them out.
            case PlayerAction { Action: "Activate", ManaSpent: null, What: ObjectSelector { Filter: { Qualifiers: null or { Count: 0 }, With: [Related { Relation: Relation.AbilityOf, To: ObjectSelector { Filter: { } madeBy } }] } } } forMana when evt is ManaAbilityResolved made:
                // (Sacrificed to make it, as it last was.)
                return (after.Object(made.Source) is { Zone: Zone.Battlefield } maker ? maker : after.LastKnownOf(made.Source)) is { } madeIt && PlayerIs(forMana.Player, madeIt.Controller, source)
                    && Filters.Matches(after, madeBy, madeIt, source.Controller, source.Id, ctx: madeBy.Controller?.Player is Reference ? EffectContext.Snapshot(after, source.Controller, source.Id) with { TriggerSubject = TargetRef.Of(madeIt.Controller) } : null)
                    ? new Matched(true, TargetRef.Of(madeIt.Controller)) : null;

            case PlayerAction { Action: "Activate" } activated when evt is AbilityActivated ability:
            {
                if (!PlayerIs(activated.Player, ability.Item.Controller, source))
                    return null;
                var holder = ability.Item.Source is { } id ? after.Object(id) : null;
                // Sacrificed to pay for its own ability, it was an artifact or creature (Ashnod the Uncaring).
                if (holder is { Zone: Zone.Graveyard } && ability.Item.SacrificedToActivate > 0 && after.LastKnownOf(holder.Id) is { } sacrificedHolder)
                    holder = sacrificedHolder;
                var fits = Characteristics.AbilityHolders(activated.What) switch
                {
                    Self => holder?.Id == source.Id,
                    // "An ability of equipped creature": the one this is attached to.
                    ObjectSelector { Quantifier: Quantifier.Attached } => holder is not null && source.AttachedTo == holder.Id,
                    // "An eternalize or embalm ability": anything's, of those keywords (below) — its card exiled to pay for it.
                    ObjectSelector { Filter: null or { Kinds: null, Qualifiers: null or { Count: 0 }, With: null, Controller: null, Zone: null } } => holder is not null,
                    ObjectSelector { Filter: var filter } => holder is not null
                        && Filters.Matches(after, filter is null ? null : filter with { With = filter.With?.Where(x => x is not Targeting).ToList() is { Count: > 0 } rest ? rest : null }, holder, source.Controller, source.Id,
                            // "An ability of an artifact they control" (Avalanche of Sector 7): the one who activated it.
                            ctx: filter?.Controller?.Player is Reference ? EffectContext.Snapshot(after, source.Controller, source.Id) with { TriggerSubject = TargetRef.Of(ability.Item.Controller) } : null),
                    _ => true,
                };
                // "An ability that targets a creature or player": one of its targets is such a thing.
                foreach (var aimed in (activated.What as ObjectSelector)?.Filter?.With?.OfType<Targeting>() ?? [])
                    if (!(ability.Item.Targets ?? []).Any(target => aimed.Target switch
                        {
                            Self => target.IsObject && target.Object == source.Id,
                            ObjectSelector { Filter: var at } => target.IsPlayer ? at?.Kinds?.Any(k => k.Value == nameof(ObjectKind.Player)) == true
                                : target.IsObject && after.Object(target.Object.Value) is { } hit && Filters.Matches(after, at, hit, source.Controller, source.Id),
                            _ => true,
                        }) || aimed.Count == "Only" && ability.Item.Targets.Distinct().Count() != 1)
                        fits = false;
                // "An ability that isn't a mana ability" (abilities on the stack never are), "a loyalty ability", "an exhaust ability".
                var loyalty = holder is not null && ability.Item.AbilityIndex >= 0 && Characteristics.AbilitiesOf(after, holder).ElementAtOrDefault(ability.Item.AbilityIndex) is LoyaltyAbility;
                var exhaust = holder is not null && ability.Item.AbilityIndex >= 0 && Characteristics.AbilitiesOf(after, holder).ElementAtOrDefault(ability.Item.AbilityIndex + 1) is ActivationLimits al && al.Timings.Any(t => t.Kind == "Exhaust");
                var powerUp = holder is not null && ability.Item.AbilityIndex >= 0 && Characteristics.AbilitiesOf(after, holder).ElementAtOrDefault(ability.Item.AbilityIndex + 1) is ActivationLimits up && up.Timings.Any(t => t.Kind == "PowerUp");
                // "This creature's outlast ability", as against one something else gave it: a counter on itself, tapped for, as a sorcery.
                var outlast = holder is not null && ability.Item.AbilityIndex >= 0 && Characteristics.AbilitiesOf(after, holder) is var all
                    && all.ElementAtOrDefault(ability.Item.AbilityIndex) is ActivatedAbility { Costs: [_, TapSelf], Effect: PutCounters { Objects: Self } }
                    && all.ElementAtOrDefault(ability.Item.AbilityIndex + 1) is ActivationLimits { Timings: [{ Kind: nameof(TimingKind.SorcerySpeed) }] };
                foreach (var kind in (activated.What as ObjectSelector)?.Filter?.Qualifiers?.Where(q => q.Vocabulary is "AbilityKindWord" or "AbilityWord" or "Keyword") ?? [])
                    // ("An ability of enchanted creature with {t} in its activation cost": TapCost.)
                    if ((kind.Quality switch { "Mana" => false, "Loyalty" => loyalty, "Exhaust" => exhaust, "PowerUp" => powerUp, "Outlast" => outlast, "TapCost" => ability.HasTapCost,
                        // "With {x} in its activation cost", "if mana from a treasure was spent to activate it".
                        "XCost" => (ability.Item.Costs ?? []).OfType<PayMana>().Any(c => c.Symbols.Any(s => string.Equals(s, "{x}", StringComparison.OrdinalIgnoreCase))),
                        "ManaFromTreasure" => (ability.Item.SpentFromToActivate ?? []).Any(x => x.Made.Card.Subtypes.Contains("Treasure")), "Boast" or "Equip" => true,
                        _ when kind.Vocabulary == "Keyword" => KeywordOf(kind.Quality), _ => true }) == kind.Negated)
                        fits = false;
                // "An eternalize or embalm ability": one of them.
                foreach (var either in (activated.What as ObjectSelector)?.Filter?.With?.OfType<QualifierChoice>().Where(x => x.Options.All(o => o.Vocabulary == "Keyword")) ?? [])
                    if (!either.Options.Any(o => KeywordOf(o.Quality)))
                        fits = false;
                // Whether the ability is a keyword's: its holder has that keyword (printed, wherever the card went to pay for it).
                bool KeywordOf(string keyword) => holder is not null && (holder.Card.Keywords.Any(k => string.Equals(k, keyword, StringComparison.OrdinalIgnoreCase))
                    || Characteristics.Of(after, holder).HasKeyword(keyword));
                // "By spending four or more mana to activate it".
                if (activated.ManaSpent is { } least && (ability.Item.SpentToActivate?.Total ?? 0) < least)
                    fits = false;
                return new Matched(fits, TargetRef.Of(ability.Item.Controller), Activated: TargetRef.OfAbility(ability.Item.Id));
            }

            // "When you play another land", "whenever you play an island".
            case EffectEvent { Effect: PlayCard { Card: ObjectSelector played } play } when evt is LandPlayed land:
            {
                if (!PlayerIs(play.Player, land.Player, source) || after.Object(land.Land) is not { } landObj)
                    return null;
                // "Whenever you play a card from exile" (Prosper, Tome-Bound).
                if (play.From is { } from && from != land.From.ToString())
                    return null;
                // "When a player casts a spell" (Standstill): a land played isn't one.
                if (played.Filter?.Kinds is { Count: > 0 } asked && asked.All(x => x.Value == nameof(ObjectKind.Spell)))
                    return null;
                var filter = played.Filter with { Kinds = played.Filter.Kinds?.Where(x => x.Value is not (nameof(ObjectKind.Card) or nameof(ObjectKind.Spell))).ToList() is { Count: > 0 } kinds ? kinds : null };
                // "When you play a card exiled with this creature" (Voltaic Visionary): the card it was in exile.
                if (filter.With?.FirstOrDefault(x => x is Related { Relation: Relation.ExiledWith, To: Self }) is { } withThis)
                {
                    if (land.From != Zone.Exile || !ExileLinks.Of(after, source.Id, null).Any(x => x.Card == land.Land && x.CardZoneChanges == landObj.ZoneChangeCount - 1))
                        return null;
                    filter = filter with { With = filter.With.Where(x => !ReferenceEquals(x, withThis)).ToList() };
                }
                // "Whenever you play a card with the same name as one of the exiled cards": judged in a context, as a cast is.
                return new Matched(Filters.Matches(after, filter, landObj, source.Controller, source.Id, played.Other ? source.Id : null, ctx: JudgingPlayed(filter, after, source, land.Land)), TargetRef.Of(land.Land));
            }
            // "Whenever an opponent casts an enchantment spell", said as playing a card.
            // "Whenever a player casts an instant or sorcery card": a card, so not a copy of one cast (rule 707.12), a token.
            case EffectEvent { Effect: PlayCard { Card: ObjectSelector cast } castPlay } when evt is SpellCast:
                return Match(new SpellCastEvent(castPlay.Player, cast with
                {
                    Filter = cast.Filter with
                    {
                        Kinds = cast.Filter.Kinds?.Select(x => x.Value == nameof(ObjectKind.Card) ? new Term(nameof(ObjectKind.Spell), nameof(ObjectKind)) : x).ToList(),
                        Qualifiers = cast.Filter.Kinds?.Any(x => x is { Value: nameof(ObjectKind.Card), Vocabulary: nameof(ObjectKind) }) == true
                            ? [.. cast.Filter.Qualifiers ?? [], new Qualifier("Nontoken", Vocabulary: "Kind")]
                            : cast.Filter.Qualifiers,
                        With = castPlay.From is { } castFrom ? [.. cast.Filter.With ?? [], new CastFrom(new ZoneRef(castFrom))] : cast.Filter.With,
                    },
                }), evt, source, after, before);

            // "Whenever a spell or ability causes a player to shuffle their library, … deals 2 damage to that player."
            // "Whenever you untap one or more permanents during your untap step": once for the step, that many.
            case EffectEvent { Effect: Untap { During: DuringPhase { Phase.Phase: "UntapStep" or "Untap" } during } } when evt is UntapStepUntapped stepped:
                return new Matched(during.Phase.Whose is null || PlayerIs(during.Phase.Whose, stepped.Player, source), TargetRef.Of(stepped.Player), Amount: stepped.Count);

            case EffectEvent { Effect: Shuffle shuffle } when evt is LibraryShuffled reshuffled:
                return new Matched(shuffle.Player is null || PlayerIs(shuffle.Player, reshuffled.Player, source), TargetRef.Of(reshuffled.Player));

            // "Whenever you create a Blood token": a token of that name created under this controller.
            case EffectEvent { Effect: CreateTokens { Token: TokenSpec { Predefined: { } tokenName } } } when evt is ObjectCreated { Object: { IsToken: true, Zone: Zone.Battlefield } made }:
                return made.Controller == source.Controller && CardDefinition.Normalize(made.Card.Name) == CardDefinition.Normalize(tokenName) ? new Matched(true, TargetRef.Of(made.Id)) : null;

            // "Whenever a permanent you control enters tapped, untap it."
            case EffectEvent { Effect: EntersBattlefield { Objects: ObjectSelector entering, States: ["Tapped"] } } when evt is ZoneMoved { To: Zone.Battlefield, Tapped: true } tappedIn:
                return after.Object(tappedIn.Object) is { Zone: Zone.Battlefield } cameTapped && Filters.Matches(after, entering.Filter, cameTapped, source.Controller, source.Id, entering.Other ? source.Id : null)
                    ? new Matched(true, TargetRef.Of(tappedIn.Object), Bound: tappedIn.Object)
                    : null;

            // "Whenever you put one or more -1/-1 counters on a creature", "whenever you put one or more +1/+1 counters on this creature":
            // counters put by this controller's effects (or, where no one put them, on something they control); "that many" is how many.
            case EffectEvent { Effect: PutCounters put } when evt is CountersChanged { Delta: > 0 } placed:
            {
                if (put.Counters?.Kind is { } kind && kind != placed.Kind)
                    return null;
                var receiver = after.Object(placed.Object) ?? before.Object(placed.Object);
                if (placed.By is { } by ? by != source.Controller : receiver?.Controller != source.Controller)
                    return null;
                var fits = put.Objects switch
                {
                    null or Self => placed.Object == source.Id,
                    ObjectSelector selector => receiver is not null && Filters.Matches(after, selector.Filter, receiver, source.Controller, source.Id, selector.Other ? source.Id : null),
                    _ => false,
                };
                return fits ? new Matched(true, TargetRef.Of(placed.Object), Amount: placed.Delta) : null;
            }
            // "… on a permanent or player" (All Will Be One): poison, energy and other counters a player gets.
            case EffectEvent { Effect: PutCounters { Objects: ObjectSelector { Filter.Kinds: { } receivers } } given } when evt is PoisonChanged { Delta: > 0 } or EnergyChanged { Delta: > 0 } or PlayerCountersChanged { Delta: > 0 }
                && receivers.Any(x => x.Value == nameof(ObjectKind.Player)):
            {
                var (getter, kind, count, giver) = evt switch
                {
                    PoisonChanged x => (x.Player, "poison", x.Delta, x.By),
                    EnergyChanged x => (x.Player, "energy", x.Delta, x.By),
                    PlayerCountersChanged x => (x.Player, x.Kind, x.Delta, x.By),
                    _ => default,
                };
                return giver == source.Controller && (given.Counters?.Kind is not { } named || named == kind) ? new Matched(true, TargetRef.Of(getter), Amount: count) : null;
            }

            // "Whenever this creature deals damage to a dinosaur", "whenever a creature deals damage to this creature", "whenever this
            // creature deals 6 or more damage to an opponent", "whenever equipped creature deals combat damage to defending player".
            case EffectEvent { Effect: DealDamage { Portions: [var portion] } dealing } when evt is DamageDealt { Source: { } dealerId } damage:
            {
                if ((dealing.Kind == "Combat" || portion.Kind == "Combat") && !damage.Combat)
                    return null;
                var dealer = after.Object(dealerId) ?? before.Object(dealerId);
                var bySource = dealing.Source switch
                {
                    null or Self => dealerId == source.Id,
                    // "Is dealt 3 or more damage", "by a single source": whatever dealt it.
                    // "Whenever a source you control deals 5 or more damage to a player": a source of that controller's.
                    ObjectSelector { Filter: { Kinds: [{ Value: "Source" }], Controller: { Player: PlayerSelector { Kind: PlayerKind.You }, Relation: "Control", Negated: false } } } =>
                        (before?.Object(dealerId) ?? dealer)?.Controller == source.Controller,
                    ObjectSelector { Filter.Kinds: [{ Value: "Source" }] } => true,
                    ObjectSelector selector => dealer is not null && Filters.Matches(after, selector.Filter, dealer, source.Controller, source.Id, selector.Other ? source.Id : null),
                    _ => false,
                };
                if (!bySource)
                    return null;
                var victim = damage.Target.IsObject ? after.Object(damage.Target.Object.Value) ?? before.Object(damage.Target.Object.Value) : null;
                // "Deals damage to you or a white creature you control": either will do.
                bool Hit(Selector to) => to switch
                {
                    null => true,
                    Self => damage.Target.IsObject && damage.Target.Object == source.Id,
                    // "Whenever this creature deals combat damage to defending player" (Electryte), "whenever a creature deals combat damage to its owner" (The Beast).
                    PlayerSelector { Kind: PlayerKind.DefendingPlayer } => damage.Target.IsPlayer && damage.Target.Player.Value != (before?.Object(dealerId) ?? dealer)?.Controller,
                    PlayerSelector { Kind: PlayerKind.OwnerOf } => damage.Target.IsPlayer && damage.Target.Player.Value == dealer?.Owner,
                    PlayerSelector player => damage.Target.IsPlayer && PlayerIs(player, damage.Target.Player.Value, source),
                    ObjectSelector selector => victim is not null && Filters.Matches(after, selector.Filter, victim, source.Controller, source.Id, selector.Other ? source.Id : null),
                    Union union => union.Members.Any(Hit),
                    _ => false,
                };
                if (!Hit(portion.To))
                    return null;
                if (portion.Amount is Bound { Value: Fixed threshold } bound && !Filters.Compare(damage.Amount, bound.Comparison, threshold.Value))
                    return null;
                // "That creature" is the one dealt the damage, or, when this was what was hit, the one that dealt it.
                // The source dealing it is what the source's binding names ("… deals that much damage to that creature").
                return new Matched(true, portion.To is Self ? TargetRef.Of(dealerId) : damage.Target, Amount: damage.Amount, Bound: dealing.Source is ObjectSelector { Binding: not null } ? dealerId : null);
            }

            // "Whenever a creature you control explores", "whenever you clash", "when you proliferate": this controller's keyword action.
            // "Whenever a creature you control explores a land card", "… a nonland card": the card it revealed (KeywordActionTaken.Other).
            case EffectEvent { Effect: KeywordAction { Actions: [{ Keyword: "Explore", Parameter: "Land" or "Nonland" } explored] } exploring } exploringEvent
                when evt is KeywordActionTaken { Keyword: "Explore", Other: { } revealedId } && (after.Object(revealedId) ?? before.Object(revealedId)) is { } revealed
                    && revealed.Card.IsLand == (explored.Parameter == "Land"):
                return Match(exploringEvent with { Effect = exploring with { Actions = [explored with { Parameter = null }] } }, evt, source, after, before);
            case EffectEvent { Effect: KeywordAction { Actions: [{ Keyword: "Explore", Parameter: "Land" or "Nonland" }] } }:
                return null;
            case EffectEvent { Effect: KeywordAction { Actions: [{ Keyword: var keyword }], Objects: var actedOn } } when evt is KeywordActionTaken taken && taken.Keyword == keyword
                && (actedOn is not ObjectSelector { Filter: var actedFilter } || taken.Object is { } actedId && (after.Object(actedId) ?? before.Object(actedId)) is { } actedObject
                    && Filters.Matches(after, (actedFilter ?? new ObjectFilter()) with { Zone = null }, actedObject with { Zone = Zone.Battlefield }, source.Controller, source.Id)):
                // (Of a clash, whether that player won it, which "if you won" asks as the trigger resolves.)
                return taken.Player == source.Controller ? new Matched(true, taken.Object is { } acted ? TargetRef.Of(acted) : TargetRef.Of(taken.Player), Amount: keyword == "Clash" ? taken.Amount : null) : null;

            // "Whenever this creature phases in", "whenever this creature phases out".
            case EffectEvent { Effect: Phasing phasing } when evt is PhaseChanged changed && changed.Out == (phasing.Direction == "Out"):
            {
                if (phasing.Objects is null or Self)
                    return new Matched(changed.Object == source.Id, TargetRef.Of(changed.Object));
                var phased = (changed.Out ? before : after).Object(changed.Object);
                // "One or more other permanents phase out" (The War Doctor): not its own going.
                if (phased is null || phasing.Objects is not ObjectSelector { Filter: var kind, Other: var another } || another && changed.Object == source.Id || kind is not null && !Filters.Matches(changed.Out ? before : after, kind with { Zone = null }, phased, source.Controller, source.Id))
                    return null;
                return new Matched(true, TargetRef.Of(changed.Object));
            }

            // "Whenever a player loses the game" (Elbrus // Withengar Unbound, Blood Tyrant).
            case EffectEvent { Effect: GameOutcome { Result: "Lose", Cant: false } outcome } when evt is PlayerLost lost:
                return new Matched(outcome.Player is null || PlayerIs(outcome.Player, lost.Player, source), TargetRef.Of(lost.Player));

            case EffectEvent { Effect: Draw draw } when evt is Drew { Card: not null } drew:
                // "Whenever an opponent draws a card except the first one they draw in each of their draw steps".
                if (draw.ExceptFirstDraw == true && drew.DrawStep)
                    return null;
                // "When the chosen player draws a card with the chosen name": the card drawn, as it is in hand.
                if (draw.Filter is { } drawnFilter && (after.Object(drew.Card.Value) is not { } drawnCard
                    || !Filters.Matches(after, drawnFilter with { Zone = null }, drawnCard, source.Controller, source.Id)))
                    return null;
                return new Matched(PlayerIs(draw.Player, drew.Player, source), TargetRef.Of(drew.Player));

            case EffectEvent { Effect: ChangeZone { To.Zone: nameof(Zone.Battlefield), Objects: ObjectSelector arriving } } when evt is ZoneMoved { To: Zone.Battlefield } arrived:
            {
                var permanent = after.Object(arrived.Object);
                if (permanent is null || arriving.Filter is { } wanted && !Filters.Matches(after, wanted with { Zone = null }, permanent, source.Controller, source.Id))
                    return null;
                return new Matched(true, TargetRef.Of(arrived.Object));
            }

            case EffectEvent { Effect: Discard discard } when evt is Discarded thrown:
            {
                if (!PlayerIs(discard.Player, thrown.Player, source))
                    return null;
                var card = after.Object(thrown.Card) ?? before.Object(thrown.Card);
                if (card is null || discard.Filter is { } wanted && !Filters.Matches(after, wanted with { Zone = null }, card with { Zone = Zone.Battlefield }, source.Controller, source.Id))
                    return null;
                return new Matched(true, TargetRef.Of(thrown.Card));
            }

            // "Whenever you tap an untapped creature an opponent controls": an effect of yours tapped it.
            case EffectEvent { Effect: Tap { Objects: ObjectSelector tapping } } when evt is Tapped { By: { } tapper } tapped:
            {
                if (tapper != source.Controller || before.Object(tapped.Object) is not { } untapped)
                    return null;
                return new Matched(Filters.Matches(before, tapping.Filter, untapped, source.Controller, source.Id), TargetRef.Of(tapped.Object));
            }

            // "Whenever an opponent searches their library".
            case PlayerAction { Action: "SearchedLibrary" } searching when evt is LibrarySearched searched:
                return new Matched(PlayerIs(searching.Player, searched.Player, source), TargetRef.Of(searched.Player));

            // "Whenever you sacrifice a permanent".
            case PlayerAction { Action: "Sacrifice", What: null or ObjectSelector } sacrificing when evt is Sacrificed given:
            {
                if (!PlayerIs(sacrificing.Player, given.Player, source))
                    return null;
                var given_ = before.Object(given.Object) ?? after.Object(given.Object);
                var wanted = sacrificing.What as ObjectSelector;
                return new Matched(wanted is null || given_ is not null && Filters.Matches(before, wanted.Filter, given_ with { Zone = Zone.Battlefield }, source.Controller, source.Id, wanted.Other ? source.Id : null), TargetRef.Of(given.Object));
            }

            case EffectEvent { Effect: Sacrifice sacrifice } when evt is Sacrificed sacrificed:
            {
                if (!PlayerIs(sacrifice.Player, sacrificed.Player, source))
                    return null;
                var victim = before.Object(sacrificed.Object) ?? after.Object(sacrificed.Object);
                var fits = sacrifice.Objects switch
                {
                    Self => sacrificed.Object == source.Id,
                    ObjectSelector selector => victim is not null && Filters.Matches(before, selector.Filter, victim with { Zone = Zone.Battlefield }, source.Controller, source.Id, selector.Other ? source.Id : null),
                    _ => false,
                };
                return new Matched(fits, TargetRef.Of(sacrificed.Object));
            }

            case EitherEvent either:
                foreach (var option in either.Events)
                    if (Match(option, evt, source, after, before) is { Fires: true } matched)
                        return matched;
                return null;

            default:
                return null;
        }
    }

    static Matched MatchObjectEvent(ObjectEvent trigger, GameEvent evt, GameObject source, GameState after, GameState before)
    {
        foreach (var name in trigger.Events)
        {
            var result = name switch
            {
                // "When this land enters untapped": not when it entered tapped.
                "EntersUntapped" when evt is ZoneMoved { To: Zone.Battlefield } enteredUntapped && (enteredUntapped.Tapped || after.Object(enteredUntapped.Object)?.Tapped == true) =>
                    null,
                // "Whenever one or more lands enter … without being played": an effect put it there.
                "EntersWithoutBeingPlayed" when evt is ZoneMoved { To: Zone.Battlefield, EffectOf: not null } unplayed =>
                    Subject(trigger, unplayed.Object, source, after, before: null, under: trigger.UnderControlOf),
                // "Whenever equipped creature mentors a creature": what it mentored is "that creature".
                "Mentors" when evt is KeywordActionTaken { Keyword: "Mentored", Object: { } mentor, Other: { } mentored } =>
                    Subject(trigger, mentor, source, after, before) is { Fires: true } taught ? taught with { Subject = TargetRef.Of(mentored), Bound = mentor } : null,
                "EntersTheBattlefield" or "Enters" or "EntersOrTransforms" or "EntersUntapped" when evt is ZoneMoved { To: Zone.Battlefield } entered =>
                    Subject(trigger, entered.Object, source, after, before: null, under: trigger.UnderControlOf),
                // "Whenever a permanent you control enters transformed."
                "EntersTransformed" when evt is ZoneMoved { To: Zone.Battlefield } enteredBack && after.Object(enteredBack.Object) is { Transformed: true } =>
                    Subject(trigger, enteredBack.Object, source, after, before: null, under: trigger.UnderControlOf),
                "EntersFromAGraveyard" when evt is ZoneMoved { To: Zone.Battlefield, From: Zone.Graveyard } fromGraveyard =>
                    Subject(trigger, fromGraveyard.Object, source, after, before: null, under: trigger.UnderControlOf),
                "EntersFromYourGraveyard" when evt is ZoneMoved { To: Zone.Battlefield, From: Zone.Graveyard } fromYours && after.Object(fromYours.Object)?.Owner == source.Controller =>
                    Subject(trigger, fromYours.Object, source, after, before: null, under: trigger.UnderControlOf),
                // "Whenever this creature becomes tapped to pay a teamwork cost" (Game.PlanTeamwork).
                "BecomesTappedToPayATeamworkCost" when evt is KeywordActionTaken { Keyword: "Teamwork", Object: { } teamed } =>
                    Subject(trigger, teamed, source, after, before: null, under: trigger.UnderControlOf),
                // "Whenever a land you control enters from anywhere other than your hand": from another's hand too; a token comes from nowhere.
                "EntersFromAnywhereButHand" when evt is ZoneMoved { To: Zone.Battlefield } elsewhere && (elsewhere.From != Zone.Hand || after.Object(elsewhere.Object)?.Owner != source.Controller) =>
                    Subject(trigger, elsewhere.Object, source, after, before: null, under: trigger.UnderControlOf),
                // "Whenever a permanent you control enters from exile."
                "EntersFromExile" when evt is ZoneMoved { To: Zone.Battlefield, From: Zone.Exile } fromExile =>
                    Subject(trigger, fromExile.Object, source, after, before: null, under: trigger.UnderControlOf),
                // "When this creature enters from your hand": put onto the battlefield from there (ninjutsu), not cast.
                "EntersFromYourHand" when evt is ZoneMoved { To: Zone.Battlefield, From: Zone.Hand } fromHand && after.Object(fromHand.Object)?.Owner == source.Controller =>
                    Subject(trigger, fromHand.Object, source, after, before: null, under: trigger.UnderControlOf),
                // "Whenever a spell or ability an opponent controls causes a land to be put into your graveyard" (Sacred Ground): not one
                // you sacrificed yourself, nor one your own spell destroyed.
                "Dies" or "Die" or "IsPutIntoAGraveyardFromTheBattlefield" when trigger.ByController is { } causedBy && evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard } caused
                    && (caused.EffectOf is not { } causer || Resolver.Players(after, causedBy.Player, source.Controller, source.Id).Contains(causer) == causedBy.Negated) => null,
                // "Whenever a creature you control with one or more counters on it dies, exile that many cards" (Shadow Urchin): as many as it had.
                "Dies" or "Die" or "IsPutIntoAGraveyardFromTheBattlefield" when evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard } died =>
                    Subject(trigger, died.Object, source, after, before) is { Fires: true } dead
                        ? trigger.Subject is ObjectSelector { Filter.With: { } had } && had.OfType<WithCounters>().FirstOrDefault()?.Counters is { Count: not Fixed { Value: 0 } } counted && before.Object(died.Object) is { } asItWas
                            ? dead with { Amount = counted.Kind is { } kind ? asItWas.CountersOf(kind) : asItWas.CountersInAll } : dead
                        : null,
                // "Whenever a permanent you control is put into a graveyard" (Aetherworks Marvel, Patron of the Nezumi, Prince of
                // Thralls): only a permanent, so from the battlefield; a milled Marvel gave energy for itself.
                "IsPutIntoAGraveyard" when evt is ZoneMoved { To: Zone.Graveyard, From: not Zone.Battlefield }
                    && trigger.Subject is ObjectSelector { Filter.Kinds: { } kinds } && kinds.Any(k => k.Value == "Permanent") => null,
                "IsPutIntoAGraveyardFromAnywhere" or "IsPutIntoAGraveyard" when evt is ZoneMoved { To: Zone.Graveyard } toGraveyard =>
                    Subject(trigger, toGraveyard.Object, source, after, before),
                // "Whenever a time counter is removed from this card while it's exiled" (suspend).
                "TimeCounterRemovedWhileExiled" when evt is CountersChanged { Kind: "time", Delta: < 0 } ticked && after.Object(ticked.Object) is { Zone: Zone.Exile } =>
                    Subject(trigger, ticked.Object, source, after, before),
                // "Whenever another card is put into a graveyard from anywhere": the card as it is there.
                "PutIntoAGraveyardFromAnywhere" when evt is ZoneMoved { To: Zone.Graveyard } anyYard =>
                    Subject(trigger, anyYard.Object, source, after, before, judgedIn: Zone.Graveyard),
                // "Whenever a land card is put into your graveyard from anywhere": judged as the card it now is in the graveyard.
                "PutIntoYourGraveyardFromAnywhere" when evt is ZoneMoved { To: Zone.Graveyard } intoMine && after.Object(intoMine.Object)?.Owner == source.Controller =>
                    Subject(trigger, intoMine.Object, source, after, before, judgedIn: Zone.Graveyard),
                // "Whenever a desert card is put into your graveyard from your hand or library".
                "PutIntoYourGraveyardFromHandOrLibrary" when evt is ZoneMoved { To: Zone.Graveyard, From: Zone.Hand or Zone.Library } discardedOrMilled && after.Object(discardedOrMilled.Object)?.Owner == source.Controller =>
                    Subject(trigger, discardedOrMilled.Object, source, after, before, judgedIn: Zone.Graveyard),
                // "Whenever one or more cards are put into a library from anywhere": not one that only changes its place there.
                "PutIntoALibrary" when evt is ZoneMoved { To: Zone.Library, From: not Zone.Library } shelved && after.Object(shelved.Object) is { IsToken: false } =>
                    Subject(trigger, shelved.Object, source, after, before, judgedIn: Zone.Library),
                // "Whenever … a creature card is put into a graveyard from a library": any player's.
                "PutIntoAGraveyardFromALibrary" when evt is ZoneMoved { From: Zone.Library, To: Zone.Graveyard } milled =>
                    Subject(trigger, milled.Object, source, after, before, judgedIn: Zone.Graveyard),
                "PutIntoYourGraveyardFromYourLibrary" when evt is ZoneMoved { From: Zone.Library, To: Zone.Graveyard } fromLibrary && after.Object(fromLibrary.Object)?.Owner == source.Controller =>
                    Subject(trigger, fromLibrary.Object, source, after, before, judgedIn: Zone.Graveyard),
                "PutIntoAnOpponentsGraveyardFromAnywhere" when evt is ZoneMoved { To: Zone.Graveyard } intoTheirs && after.Object(intoTheirs.Object) is { } theirCard && theirCard.Owner != source.Controller =>
                    Subject(trigger, intoTheirs.Object, source, after, before, judgedIn: Zone.Graveyard) is { Fires: true } theirs ? theirs with { Subject = TargetRef.Of(theirCard.Owner), Bound = intoTheirs.Object } : null,
                // "Leaves the battlefield without dying", "… leaves the battlefield, if it didn't die": not to a graveyard (the subjects
                // are creatures, for which going there from the battlefield is dying).
                "LeavesTheBattlefield" or "LeaveTheBattlefield" or "LeavesTheBattlefieldWithoutDying" when evt is ZoneMoved { From: Zone.Battlefield } leaves
                    && (name != "LeavesTheBattlefieldWithoutDying" || leaves.To != Zone.Graveyard) =>
                    Subject(trigger, leaves.Object, source, after, before),
                // "Until it leaves exile": a lasting effect of an exiled card ending as it's no longer there.
                "LeavesExile" when evt is ZoneMoved { From: Zone.Exile } leftExile => Subject(trigger, leftExile.Object, source, after, before),
                "PhasesOut" when evt is PhaseChanged { Out: true } phased =>
                    Subject(trigger, phased.Object, source, after, before),
                "IsReturnedToHand" when evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Hand } bounced =>
                    Subject(trigger, bounced.Object, source, after, before),
                // "Whenever this creature evolves", "… trains", "… enlists a creature": its evolve, training or enlist ability was carried out.
                "Evolves" or "Trains" or "EnlistsACreature" when evt is KeywordActionTaken { Object: { } grown } growth && growth.Keyword == (name == "Evolves" ? "Evolved" : name == "Trains" ? "Trained" : "Enlisted") =>
                    Subject(trigger, grown, source, after, before),
                // "Whenever a creature you control fights": either of the two.
                "Fights" when evt is KeywordActionTaken { Keyword: "Fight", Object: { } fighter, Other: { } fought } =>
                    AnySubject(trigger, [fighter, fought], source, after),
                // "Whenever this creature deals damage to one or more creatures": once for all it was dealt to together (Game.CheckStateAndTriggers).
                "DealsDamageToOneOrMoreCreatures" when evt is DamageDealt { Source: { } manyDealer, Target.IsObject: true } toCreature
                    && after.Object(toCreature.Target.Object.Value) is { } damaged && Characteristics.Of(after, damaged).IsCreature =>
                    Subject(trigger, manyDealer, source, after, before),
                "DealsCombatDamageToOneOrMoreBlockingCreatures" when evt is DamageDealt { Combat: true, Source: { } beast, Target.IsObject: true } toBlocker
                    && (after.Object(toBlocker.Target.Object.Value) ?? before?.Object(toBlocker.Target.Object.Value)) is { Blocking: not null } =>
                    Subject(trigger, beast, source, after, before),
                // "Whenever you pay this enchantment's cumulative upkeep", "whenever this creature's cumulative upkeep is paid",
                // "when a player doesn't pay this enchantment's cumulative upkeep" (Interpreter UnlessPaid).
                "CumulativeUpkeepPaid" or "CumulativeUpkeepNotPaid" when evt is CumulativeUpkeepPaid upkeep && upkeep.Paid == (name == "CumulativeUpkeepPaid") =>
                    Subject(trigger, upkeep.Object, source, after, before),
                "BecomesSaddled" when evt is ChoiceRecorded { Kind: "SaddledTurn" } saddled =>
                    Subject(trigger, saddled.Object, source, after, before),
                // "Whenever this creature blocks two or more creatures."
                "BlocksTwoOrMoreCreatures" when evt is BlockersDeclared several =>
                    AnySubject(trigger, several.Blocks.GroupBy(b => b.Blocker).Where(g => g.Select(b => b.Attacker).Distinct().Count() > 1).Select(g => g.Key).ToList(), source, after),
                "DealsNoncombatDamageToAnOpponent" when evt is DamageDealt { Combat: false, Source: { } burner, Target.IsPlayer: true } burned && burned.Target.Player != source.Controller =>
                    Subject(trigger, burner, source, after, before) is { Fires: true } burn ? burn with { Subject = burned.Target, Bound = burner, Amount = burned.Amount } : null,
                "ExiledFromGraveyardsOrTheBattlefield" when evt is ZoneMoved { From: Zone.Graveyard or Zone.Battlefield, To: Zone.Exile } away =>
                    Subject(trigger, away.Object, source, after, before, judgedIn: Zone.Exile),
                "IsReturnedToYourHandFromTheBattlefield" or "IsReturnedToYourHand" when evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Hand } toMine && after.Object(toMine.Object)?.Owner == source.Controller =>
                    Subject(trigger, toMine.Object, source, after, before),
                // "Whenever a permanent is returned to a player's hand, that player discards a card": the ability is about the player.
                "IsReturnedToAPlayersHand" when evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Hand } toTheirs && after.Object(toTheirs.Object) is { } returned =>
                    Subject(trigger, toTheirs.Object, source, after, before) is { Fires: true } back ? back with { Subject = TargetRef.Of(returned.Owner), Bound = toTheirs.Object } : null,
                "IsPutIntoAGraveyardFromAnywhereOtherThanTheBattlefield" when evt is ZoneMoved { To: Zone.Graveyard, From: not Zone.Battlefield } buried =>
                    Subject(trigger, buried.Object, source, after, before, judgedIn: Zone.Graveyard),
                "PutIntoAnOpponentsGraveyardFromTheirLibrary" when evt is ZoneMoved { From: Zone.Library, To: Zone.Graveyard } milledTheirs && after.Object(milledTheirs.Object)?.Owner != source.Controller =>
                    Subject(trigger, milledTheirs.Object, source, after, before, judgedIn: Zone.Graveyard),
                // "Whenever one or more cards are put into exile from your hand or a spell or ability you control exiles one or more
                // permanents from the battlefield": tokens too, which are permanents.
                "ExiledFromYourHandOrByYou" when evt is ZoneMoved { To: Zone.Exile } byYou
                    && (byYou.From == Zone.Hand && after.Object(byYou.Object)?.Owner == source.Controller || byYou.From == Zone.Battlefield && byYou.EffectOf == source.Controller) =>
                    new Matched(true, TargetRef.Of(byYou.Object), Amount: 1),
                "PutIntoExile" when evt is ZoneMoved { To: Zone.Exile, From: not Zone.Exile } intoExile =>
                    Subject(trigger, intoExile.Object, source, after, before, judgedIn: Zone.Exile),
                "ExiledFromYourGraveyard" when evt is ZoneMoved { From: Zone.Graveyard, To: Zone.Exile } fromMine && after.Object(fromMine.Object)?.Owner == source.Controller =>
                    Subject(trigger, fromMine.Object, source, after, before, judgedIn: Zone.Exile) is { Fires: true } gone ? gone with { Amount = 1 } : null,
                // "Whenever a spell or ability you control causes one or more cards to be exiled from an opponent's library" (The Madcap Jester).
                "ExiledFromAnOpponentsLibraryByYou" when evt is ZoneMoved { From: Zone.Library, To: Zone.Exile } theirDeck && theirDeck.EffectOf == source.Controller && after.Object(theirDeck.Object)?.Owner != source.Controller =>
                    Subject(trigger, theirDeck.Object, source, after, before, judgedIn: Zone.Exile) is { Fires: true } robbed ? robbed with { Amount = 1 } : null,
                "ExiledFromYourLibrary" when evt is ZoneMoved { From: Zone.Library, To: Zone.Exile } fromDeck && after.Object(fromDeck.Object)?.Owner == source.Controller =>
                    Subject(trigger, fromDeck.Object, source, after, before, judgedIn: Zone.Exile) is { Fires: true } dealt ? dealt with { Amount = 1 } : null,
                // "Whenever this creature deals damage to a creature or opponent."
                "DealsDamageToACreatureOrOpponent" when evt is DamageDealt { Source: { } reaver } reaved
                    && (reaved.Target.IsPlayer ? reaved.Target.Player != source.Controller : reaved.Target.IsObject && after.Object(reaved.Target.Object.Value) is { } struck && Characteristics.Of(after, struck).IsCreature) =>
                    Subject(trigger, reaver, source, after, before) is { Fires: true } dealt ? dealt with { Subject = reaved.Target, Bound = reaver, Amount = reaved.Amount } : null,
                // "Whenever a creature deals combat damage to enchanted player": the player this curse is on.
                "DealsCombatDamageToEnchantedPlayer" when evt is DamageDealt { Combat: true, Target.IsPlayer: true, Source: { } assailant } cursed && source.AttachedToPlayer == cursed.Target.Player =>
                    Subject(trigger, assailant, source, after, before) is { Fires: true } hit ? hit with { Subject = cursed.Target, Bound = assailant, Amount = cursed.Amount } : null,
                // "Whenever another creature you control dies or is put into exile": a permanent, from the battlefield.
                "IsPutIntoExileFromTheBattlefield" or "IsPutIntoExile" when evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Exile } exiled =>
                    Subject(trigger, exiled.Object, source, after, before),
                // "Whenever a creature you control attacks or enters attacking".
                "EntersAttacking" when evt is EnteredAttacking enteredAttacking =>
                    Subject(trigger, enteredAttacking.Object, source, after, before),
                "IsExiledWithThis" when evt is ExiledWith { Link: var linked } && linked.Source == source.Id =>
                    Subject(trigger, linked.Card, source, after, before),
                // Battalion and "this creature and at least one other Warrior attack" use the whole declaration once.
                "Attacks" when evt is AttackersDeclared together
                    && trigger.Subject is Union { Conjunction: Connective.And, Members: [Self or ObjectSelector { Quantifier: Quantifier.Attached }, ObjectSelector { Quantifier: Quantifier.Count, Other: true, Count: Bound bound } group] } pair =>
                    // "Whenever equipped creature and at least one other creature attack": the creature this is attached to.
                    (pair.Members[0] is Self ? source.Id : source.AttachedTo) is { } leader ? AttackTogether(together, source, leader, after, group, bound) : null,
                "Attacks" or "AttacksOrBlocks" or "AttacksAlone" when evt is AttackersDeclared attackers =>
                    name is "AttacksAlone" && attackers.Attackers.Count != 1 ? null : AnySubject(trigger, attackers.Attackers, source, after),
                // "Whenever a creature you control attacks a player, if no other creatures are attacking that player": others may
                // attack that player's planeswalkers.
                "AttacksAPlayerNoOtherDoes" when evt is AttackersDeclared attackers =>
                    attackers.Attackers.Where(id => AttacksAs("AttacksAPlayer", id, source, after)).ToList() is [var lone] ? AnySubject(trigger, [lone], source, after) : null,
                // What each attacker attacks (508.1b): "whenever a creature attacks you", "attacks a player", "attacks a player alone",
                // "attacks you or a planeswalker you control", "attacks a planeswalker", "attacks a battle".
                "AttacksYou" or "AttacksAnOpponent" or "AttacksAPlayer" or "AttacksAPlayerAlone" or "AttacksYouOrAPlaneswalkerYouControl" or "AttacksAnOpponentOrTheirPlaneswalker" or "AttacksAPlaneswalker" or "AttacksABattle" or "AttacksEnchantedPlayer" or "AttacksThePlayerWithTheMostLife" or "AttacksTheMonarch" when evt is AttackersDeclared attacking =>
                    name is "AttacksAPlayerAlone" && attacking.Attackers.Count != 1 ? null
                        : AnySubject(trigger, attacking.Attackers.Where(id => AttacksAs(name, id, source, after)), source, after),
                // (An arm that takes the event is the only one asked: "blocks or becomes blocked" looks at both sides in its own.)
                "BlocksOrBecomesBlocked" when evt is BlockersDeclared either =>
                    AnySubject(trigger, either.Blocks.SelectMany(b => new[] { b.Blocker, b.Attacker }).Distinct(), source, after),
                "Blocks" or "AttacksOrBlocks" or "BlocksACreature" when evt is BlockersDeclared blockers =>
                    AnySubject(trigger, blockers.Blocks.Select(b => b.Blocker).Distinct(), source, after),
                "BecomesBlocked" when evt is BlockersDeclared blocked =>
                    AnySubject(trigger, blocked.Blocks.Select(b => b.Attacker).Distinct(), source, after),
                // Blocked by an effect, or by a creature put onto the battlefield blocking, it becomes blocked too (rule 509.3c).
                "BecomesBlocked" or "BlocksOrBecomesBlocked" when evt is BecameBlocked madeBlocked =>
                    Subject(trigger, madeBlocked.Attacker, source, after, before),
                // "Whenever this creature attacks and isn't blocked": once blockers are declared, an attacker none block.
                "AttacksAndIsntBlocked" when evt is BlockersDeclared declared =>
                    AnySubject(trigger, after.Battlefield.Where(x => x.Attacking && !declared.Blocks.Any(b => b.Attacker == x.Id)).Select(x => x.Id).ToList(), source, after),
                "BecomesMonstrous" when evt is CountersChanged { Kind: "monstrous", Delta: > 0 } monstrous =>
                    Subject(trigger, monstrous.Object, source, after, before),
                // "Whenever this creature crews a vehicle, that vehicle …": the vehicle is what the ability is about.
                "CrewsAVehicle" when evt is Crewed { Saddle: false } crewed =>
                    Subject(trigger, crewed.Creature, source, after, before) is { Fires: true } ? new Matched(true, TargetRef.Of(crewed.Vehicle)) : null,
                // "Whenever this creature saddles a Mount": the Mount is what the ability is about.
                "SaddlesAMount" when evt is Crewed { Saddle: true } saddled =>
                    Subject(trigger, saddled.Creature, source, after, before) is { Fires: true } ? new Matched(true, TargetRef.Of(saddled.Vehicle)) : null,
                // "Whenever this vehicle becomes crewed": once for each crew ability, however many creatures crewed it.
                "BecomesCrewed" when evt is BecameCrewed { Saddle: false } crewedVehicle => Subject(trigger, crewedVehicle.Vehicle, source, after, before),
                "BecomesTapped" when evt is Tapped tapped => Subject(trigger, tapped.Object, source, after, before),
                // Attacking taps a creature without vigilance (508.1f): it becomes tapped (Armored Scrapgorger).
                "BecomesTapped" when evt is AttackersDeclared tappedToAttack =>
                    AnySubject(trigger, tappedToAttack.Attackers.Where(id => before.Object(id) is { Tapped: false } && after.Object(id) is { Tapped: true }), source, after),
                // "Becomes tapped, if it isn't being declared as an attacker" (Verity Circle): any other way, later in combat too.
                "BecomesTappedNotToAttack" when evt is Tapped otherwise => Subject(trigger, otherwise.Object, source, after, before),
                "BecomesUntapped" when evt is Untapped untapped => Subject(trigger, untapped.Object, source, after, before),
                "IsTurnedFaceDown" when evt is TurnedFace { FaceDown: true } turnedDown => Subject(trigger, turnedDown.Object, source, after, before),
                "DealsCombatDamageToAPlayer" or "DealsCombatDamageToAPlayerOrPlaneswalker" or "DealsCombatDamageToAPlayerOrBattle" or "DealsCombatDamageToAnOpponent" or "DealsCombatDamageToOneOfYourOpponents" or "DealsCombatDamageToYou"
                    when evt is DamageDealt { Combat: true, Source: { } dealer } combat && (combat.Target.IsPlayer || OfType(name == "DealsCombatDamageToAPlayerOrPlaneswalker" ? "Planeswalker" : name == "DealsCombatDamageToAPlayerOrBattle" ? "Battle" : null, combat.Target, before))
                        && (name != "DealsCombatDamageToYou" || combat.Target.Player == source.Controller) && (!(name is "DealsCombatDamageToAnOpponent" or "DealsCombatDamageToOneOfYourOpponents") || combat.Target.Player != source.Controller) =>
                    Subject(trigger, dealer, source, after, before) is { Fires: true } m ? m with { Subject = combat.Target, Bound = dealer, Amount = combat.Amount } : null,
                "DealsCombatDamageToACreature" when evt is DamageDealt { Combat: true, Source: { } dealer5 } combat5 && Recipient("DealsDamageToACreature", combat5, source, after) =>
                    Subject(trigger, dealer5, source, after, before) is { Fires: true } m5 ? m5 with { Subject = combat5.Target, Bound = dealer5, Amount = combat5.Amount } : null,
                // "Whenever this creature deals combat damage to a creature, if that creature was dealt excess damage": that excess, as "that much".
                "DealsExcessCombatDamageToACreature" when evt is DamageDealt { Combat: true, Target.IsObject: true, Source: { } overkiller } overkill
                    && Recipient("DealsDamageToACreature", overkill, source, after) && ExcessOf(overkill, before) is > 0 and var beyond =>
                    Subject(trigger, overkiller, source, after, before) is { Fires: true } m6 ? m6 with { Subject = overkill.Target, Bound = overkiller, Amount = beyond } : null,
                // "Once each turn, you may play … When you do, …": this permanent's own permission used (Permissions.PermissionUsed).
                "PlayPermissionUsed" when evt is ChoiceRecorded { Kind: Game.PermissionUsed } usedNow => Subject(trigger, usedNow.Object, source, after, before),
                "LeaveYourGraveyard" or "LeavesYourGraveyard" when evt is ZoneMoved { From: Zone.Graveyard } left && before.Object(left.Object)?.Owner == source.Controller =>
                    Subject(trigger, left.Object, source, after, before, judgedIn: Zone.Graveyard),
                "PutIntoYourHandFromYourGraveyard" when evt is ZoneMoved { From: Zone.Graveyard, To: Zone.Hand } raisedUp && after.Object(raisedUp.Object)?.Owner == source.Controller =>
                    Subject(trigger, raisedUp.Object, source, after, before, judgedIn: Zone.Hand),
                // "Whenever a spell or ability an opponent controls destroys a noncreature permanent you control": as it's destroyed.
                "Destroyed" or "IsDestroyed" when evt is Destroyed destroyed
                    && (trigger.ByController is not { } destroyer || destroyed.By is { } by && Resolver.Players(after, destroyer.Player, source.Controller, source.Id).Contains(by) != destroyer.Negated) =>
                    // "… you may destroy target permanent that opponent controls": the one who destroyed it is who the trigger is about.
                    Subject(trigger, destroyed.Object, source, after, before) is { Fires: true } wrecked && trigger.ByController is not null && destroyed.By is { } wrecker
                        ? wrecked with { Subject = TargetRef.Of(wrecker), Bound = destroyed.Object } : Subject(trigger, destroyed.Object, source, after, before),
                // "Whenever a noncreature artifact is sacrificed or destroyed" (Jaws, Relentless Predator).
                "Sacrificed" or "IsSacrificed" when evt is Sacrificed sacrificedOne =>
                    Subject(trigger, sacrificedOne.Object, source, after, before),
                "LeaveAnOpponentsGraveyard" when evt is ZoneMoved { From: Zone.Graveyard } leftTheirs && before.Object(leftTheirs.Object) is { } theirs
                    && theirs.Owner != source.Controller =>
                    Subject(trigger, leftTheirs.Object, source, after, before, judgedIn: Zone.Graveyard),
                // "Whenever a source you control deals noncombat damage to a creature equal to that creature's toughness": the toughness
                // as it was when the damage was dealt.
                "DealsNoncombatDamageEqualToToughness" when evt is DamageDealt { Combat: false, Source: { } dealer6, Target.IsObject: true } exact
                    && (before.Object(exact.Target.Object.Value) ?? after.Object(exact.Target.Object.Value)) is { } struck
                    && Characteristics.Of(before.Object(struck.Id) is not null ? before : after, struck) is { IsCreature: true } struckTraits && struckTraits.Toughness == exact.Amount =>
                    Subject(trigger, dealer6, source, after, before, judgedIn: DealerZone(dealer6, after)) is { Fires: true } m6 ? m6 with { Subject = exact.Target, Bound = dealer6, Amount = exact.Amount } : null,
                // "Whenever an opponent mills a nonland card": about the card, once for each.
                "IsMilled" when evt is Milled milled =>
                    Subject(trigger, milled.Card, source, after, before, judgedIn: Zone.Graveyard),
                "DealsCombatDamage" when evt is DamageDealt { Combat: true, Source: { } dealer2 } combat2 =>
                    Subject(trigger, dealer2, source, after, before) is { Fires: true } m2 ? m2 with { Subject = combat2.Target, Bound = dealer2, Amount = combat2.Amount } : null,
                // "Deals damage to one or more permanents and/or players": once for all it deals at one time (Game.CheckStateAndTriggers).
                "DealsDamageToOneOrMore" or "DealsDamage" or "DealsDamageToAPlayer" or "DealsDamageToAnOpponent" or "DealsDamageToAnOpponentOrBattle" or "DealsDamageToACreature" or "DealsDamageToYou" or "DealsDamageToAPlayerOrPlaneswalker"
                    when evt is DamageDealt { Source: { } dealer3 } any && (trigger.Exactly is not Fixed { Value: var exact } || any.Amount == exact) && Recipient(name, any, source, after) && DealtTo(trigger.Other, any, source, after) =>
                    // "Whenever a source deals damage to this creature, that source's controller …": about the source, as the creature is the ability's own.
                    // "Whenever a source an opponent controls deals damage to you, that player sacrifices a permanent" (Michiko Konda): its controller, as you are "you".
                    Subject(trigger, dealer3, source, after, before, judgedIn: DealerZone(dealer3, after)) is { Fires: true } m3 ? m3 with { Subject = trigger.Other is Self or Union || name == "DealsDamageToYou" ? TargetRef.Of(dealer3) : any.Target, Bound = dealer3, Amount = any.Amount } : null,
                // "Whenever combat damage is dealt to you or a planeswalker you control" (Vengeful Pharaoh): the player's half.
                "IsDealtDamage" or "IsDealtCombatDamage" or "IsDealtNoncombatDamage" when evt is DamageDealt { Target: { IsPlayer: true } damaged } suffered && trigger.Subject is Union { Members: var either }
                    && (name == "IsDealtDamage" || suffered.Combat == (name == "IsDealtCombatDamage")) && either.OfType<PlayerSelector>().Any(x => PlayerIs(x, damaged.Player.Value, source)) =>
                    new Matched(true, damaged, Amount: suffered.Amount),
                // "When enchanted creature is dealt damage, destroy it": "it" is the creature dealt damage (what the subject's
                // binding names), the source being "that source".
                // "Whenever Smaug is dealt noncombat damage, create that many treasure tokens": damage not dealt in combat.
                "IsDealtDamage" or "IsDealtCombatDamage" or "IsDealtNoncombatDamage" when evt is DamageDealt { Target.IsObject: true } hit && (name == "IsDealtDamage" || hit.Combat == (name == "IsDealtCombatDamage")) =>
                    Subject(trigger, hit.Target.Object.Value, source, after, before) is { Fires: true } m4 ? m4 with { Subject = hit.Source is { } s ? TargetRef.Of(s) : null, Bound = hit.Target.Object.Value, Amount = hit.Amount } : null,
                // "Whenever a creature or planeswalker an opponent controls is dealt excess noncombat damage": the excess, as "the excess".
                "IsDealtExcessDamage" or "IsDealtExcessNoncombatDamage" when evt is DamageDealt { Target.IsObject: true } over && (name == "IsDealtExcessDamage" || !over.Combat)
                    && ExcessOf(over, before) is > 0 and var excess =>
                    Subject(trigger, over.Target.Object.Value, source, after, before) is { Fires: true } m5 ? m5 with { Bound = over.Target.Object.Value, Amount = excess } : null,
                // "Whenever a spell or ability you control causes you to lose exactly 1 life": not damage, nor life paid.
                "CausesYouToLoseLife" when evt is LifeChanged { Delta: < 0, Reason: "lose", Source: { } drainer } drained && drained.Player == source.Controller
                    && (trigger.Exactly is not Fixed { Value: var lost } || -drained.Delta == lost) =>
                    Subject(trigger, drainer, source, after, before, judgedIn: DealerZone(drainer, after)) is { Fires: true } m8 ? m8 with { Amount = -drained.Delta } : null,
                // "Whenever a white instant or sorcery spell causes you to gain life": what gained the source's controller life.
                "CausesYouToGainLife" when evt is LifeChanged { Delta: > 0, Source: { } giver } gained && gained.Player == source.Controller =>
                    Subject(trigger, giver, source, after, before, judgedIn: DealerZone(giver, after)) is { Fires: true } m7 ? m7 with { Amount = gained.Delta } : null,
                "Cast" when evt is SpellCast cast && cast.Item.Spell is { } spellId =>
                    Subject(trigger, spellId, source, after, before),
                // "When you play a card this way": the card named, cast as a spell or played as a land.
                "Played" when evt is SpellCast { Item.Spell: { } playedSpell } =>
                    Subject(trigger, playedSpell, source, after, before),
                "Played" when evt is LandPlayed playedOne =>
                    Subject(trigger, playedOne.Land, source, after, before),
                // "Whenever a spell or ability you control counters a spell": countered by that player's.
                "Countered" when evt is Countered countered && before.Stack.FirstOrDefault(x => x.Id == countered.StackId)?.Spell is { } counteredSpell
                    && (trigger.ByController is not { } counterer || countered.By is { } by && Resolver.Players(after, counterer.Player, source.Controller, source.Id).Contains(by) != counterer.Negated) =>
                    Subject(trigger, counteredSpell, source, after, before, judgedIn: Zone.Stack),
                "Discarded" when evt is Discarded discarded && DiscardedBy(trigger, discarded, source, after) =>
                    // (A card, as it is where it went: Pure Intentions never saw one.)
                    Subject(trigger, discarded.Card, source, after, before, judgedIn: Zone.Graveyard),
                // "Whenever one or more +1/+1 counters are put on Lonis, investigate that many times": "that many" is the counters put.
                "CountersPut" when evt is CountersChanged { Delta: > 0 } put && CountersFit(trigger.Counters, put, after)
                    && (trigger.Actor is null || (put.By ?? after.Object(put.Object)?.Controller) is { } putter && PlayerIs(trigger.Actor, putter, source)) =>
                    Subject(trigger, put.Object, source, after, before) is { Fires: true } putOn
                        // "Whenever a +1/+1 counter is put on this creature" (Fathom Mage): once for each of them.
                        ? putOn with { Amount = putOn.Amount ?? put.Delta, Others = trigger.Counters is { Bound: null, Prefix: null, Count: Fixed { Value: 1 } } && put.Delta > 1 ? Enumerable.Repeat(TargetRef.Of(put.Object), put.Delta - 1).ToImmutableList() : null }
                        : null,
                // "Whenever one or more loyalty counters are removed from …": once, for that many; "whenever a +1/+1 counter is
                // removed from this creature": once for each.
                "CountersRemoved" when evt is CountersChanged { Delta: < 0 } taken && (trigger.Counters?.Kind is not { } removedKind || removedKind == taken.Kind) =>
                    Subject(trigger, taken.Object, source, after, before) is { Fires: true } removed
                        ? removed with { Amount = -taken.Delta, Others = trigger.Counters?.Bound is null && taken.Delta < -1 ? Enumerable.Repeat(TargetRef.Of(taken.Object), -taken.Delta - 1).ToImmutableList() : null }
                        : null,
                "BecomesRenowned" when evt is ChoiceRecorded { Kind: "Renowned" } renowned =>
                    Subject(trigger, renowned.Object, source, after, before),
                // (The keyword keeps it as a marker counter.)
                "BecomesRenowned" when evt is CountersChanged { Kind: "renowned", Delta: > 0 } marked =>
                    Subject(trigger, marked.Object, source, after, before),
                "IsTurnedFaceUp" when evt is TurnedFace { FaceDown: false } turnedUp =>
                    Subject(trigger, turnedUp.Object, source, after, before),
                "Mutates" when evt is Mutated mutated =>
                    Subject(trigger, mutated.Object, source, after, before),
                // "When you lose control of the creature": it comes under another player's control, or leaves the battlefield.
                "ControlLost" when evt is ControlChanged lost =>
                    Subject(trigger, lost.Object, source, after, before),
                "ControlLost" when evt is ZoneMoved { From: Zone.Battlefield } gone =>
                    Subject(trigger, gone.Object, source, after, before),
                // "When you gain control of this enchantment from another player": it came under the control of the player
                // the ability's controller is now (a permanent entering under your control isn't gained from anyone).
                "ControlGained" when evt is ControlChanged gained && gained.Controller == source.Controller =>
                    Subject(trigger, gained.Object, source, after, before),
                // "Whenever an aura becomes attached to this creature": attached after entering, or entering attached.
                // "Whenever this equipment becomes attached to a creature, tap that creature": of this permanent's own attaching,
                // the trigger is about what it became attached to (as "that creature" and "another target creature" read it).
                // "Whenever an aura you control becomes attached to a nonland permanent an opponent controls": what it's attached to is such.
                "BecomesAttached" when evt is Attached { To: { } attachedHost } attachedEvt && (trigger.Other is not Self || attachedHost == source.Id) && AttachedHostFits(trigger, attachedHost, source, after) =>
                    Subject(trigger, attachedEvt.Attachment, source, after, before) is { Fires: true } m5 ? m5 with { Bound = attachedHost, Subject = trigger.Subject is Self ? TargetRef.Of(attachedHost) : m5.Subject } : null,
                "BecomesAttached" when evt is ZoneMoved { To: Zone.Battlefield, AttachTo: { } enteringHost } enteringAttached && (trigger.Other is not Self || enteringHost == source.Id) && AttachedHostFits(trigger, enteringHost, source, after) =>
                    Subject(trigger, enteringAttached.Object, source, after, before) is { Fires: true } m6 ? m6 with { Bound = enteringHost, Subject = trigger.Subject is Self ? TargetRef.Of(enteringHost) : m6.Subject } : null,
                // "Whenever this equipment becomes unattached from a permanent, destroy that permanent": what it was attached to is bound, and what it's about.
                // (Moved to another permanent too: Captain's Hook re-equipped left its Saproling alive.)
                "BecomesUnattached" when evt is Attached detached && before.Object(detached.Attachment)?.AttachedTo is { } wasOn && detached.To != wasOn =>
                    Subject(trigger, detached.Attachment, source, after, before) is { Fires: true } m7 ? m7 with { Bound = wasOn, Subject = trigger.Subject is Self ? TargetRef.Of(wasOn) : m7.Subject } : null,
                // (And as it leaves the battlefield itself: Stitcher's Graft destroyed costs the creature that wore it.)
                "BecomesUnattached" when evt is ZoneMoved { From: Zone.Battlefield } taken && before.Object(taken.Object)?.AttachedTo is { } woreIt =>
                    Subject(trigger, taken.Object, source, after, before) is { Fires: true } m8 ? m8 with { Bound = woreIt, Subject = trigger.Subject is Self ? TargetRef.Of(woreIt) : m8.Subject } : null,
                // A permanent transforms; a card turned over as it's put onto the battlefield transformed enters transformed instead.
                "Transforms" or "EntersOrTransforms" or "TransformsInto" when evt is Transformed transformed && before.Object(transformed.Object)?.Zone is Zone.Battlefield or Zone.Stack =>
                    // "Whenever a permanent you control transforms into a non-human creature": what it has become, not what it was.
                    Subject(trigger, transformed.Object, source, after, after),
                // "When this creature exploits a creature": the exploit sacrificed something; "that creature" is what was sacrificed.
                // "Whenever a creature you control exploits a nontoken creature": what was sacrificed, as it last was.
                "ExploitsACreature" when evt is KeywordActionTaken { Keyword: "Exploit", Object: { } exploiter, Other: { } eaten }
                    && (trigger.Other is not ObjectSelector { Filter: { } eatenKind } || (before.Object(eaten) ?? after.Object(eaten) ?? after.LastKnownOf(eaten)) is { } meal && Filters.Matches(before, eatenKind with { Zone = null }, meal with { Zone = Zone.Battlefield }, source.Controller, source.Id)) =>
                    Subject(trigger, exploiter, source, after, before) is { Fires: true } exploited ? exploited with { Bound = eaten } : null,
                // "Whenever a mana ability of this creature resolves, put a number of +1/+1 counters on it equal to the amount of mana this creature produced."
                "ManaAbilityResolves" when evt is ManaAbilityResolved manaResolved =>
                    Subject(trigger, manaResolved.Source, source, after, before) is { Fires: true } resolvedMana ? resolvedMana with { Amount = manaResolved.Amount } : null,
                "IsTappedForMana" when evt is TappedForMana tappedForMana =>
                    Subject(trigger, tappedForMana.Object, source, after, before) is { Fires: true } forMana ? forMana with { Subject = TargetRef.Of(tappedForMana.Player), Bound = tappedForMana.Object } : null,
                "SacrificedForEmerge" when evt is Sacrificed { Cause: "Emerge" } emerged =>
                    Subject(trigger, emerged.Object, source, after, before),
                "ExiledFromBattlefieldWhileCrafting" when evt is ZoneMoved { From: Zone.Battlefield, To: Zone.Exile, WhileCrafting: true } crafted =>
                    Subject(trigger, crafted.Object, source, after, before),
                "BecomesTappedOrNonTapAbilityActivated" when evt is Tapped tappedArt =>
                    Subject(trigger, tappedArt.Object, source, after, before) is { Fires: true } mTap ? mTap with { Bound = tappedArt.Object } : null,
                "BecomesTappedOrNonTapAbilityActivated" when evt is AbilityActivated { HasTapCost: false, Item: { Source: { } actSrc, Controller: var actPlayer } }
                    && (trigger.Actor is null || PlayerIs(trigger.Actor, actPlayer, source)) =>
                    Subject(trigger, actSrc, source, after, before) is { Fires: true } mAct ? mAct with { Bound = actSrc } : null,
                "BecomesTappedOrNonTapAbilityActivated" when evt is ManaAbilityActivated { HasTapCost: false, Source: var manaSrc }
                    && (trigger.Actor is null || after.Object(manaSrc) is { } mObj && PlayerIs(trigger.Actor, mObj.Controller, source)) =>
                    Subject(trigger, manaSrc, source, after, before) is { Fires: true } mMana ? mMana with { Bound = manaSrc } : null,
                // "Whenever a land's ability causes you to add one or more mana of the chosen color": mana of the color chosen for
                // this permanent, made by the subject's ability for the player the trigger names. Once for all the mana one
                // ability makes (Game.PutTriggersOnStack), and not for what another permanent's ability adds on top of it.
                AddsManaOfTheChosenColor when evt is ManaAdded { Source: { } producer, Color: { } made, Amount: > 0 } added
                    && Colors.OfName(source.Chosen("Color")) == made && PlayerIs(trigger.Actor, added.Player, source) =>
                    Subject(trigger, producer, source, after, before) is { Fires: true } adding ? adding with { Subject = TargetRef.Of(added.Player), Bound = producer } : null,
                // "Whenever you tap a land for {c}": colorless mana a tap ability of the subject made for the player the trigger
                // names. Once for all the mana one ability makes (Game.PutTriggersOnStack).
                IsTappedForColorlessMana when evt is ManaAdded { Source: { } colorlessSource, Color: null, Amount: > 0 } colorless
                    && after.Object(colorlessSource) is { Tapped: true } && PlayerIs(trigger.Actor, colorless.Player, source) =>
                    Subject(trigger, colorlessSource, source, after, before) is { Fires: true } tappedForC ? tappedForC with { Subject = TargetRef.Of(colorless.Player), Bound = colorlessSource } : null,
                "BecomesTarget" when WhatTargets(evt, after, before) is { Item: { } aiming, Targets: { Count: > 0 } targeted } && TargetedBy(trigger, aiming, source, after) =>
                    BecameTargets(trigger, aiming, targeted, source, after, before),
                _ => null,
            };

            // "Whenever this creature attacks while saddled."
            if (result is { Fires: true } && trigger.While is { } condition)
            {
                bool Holds(TargetRef? subject) => Conditions.Evaluate(condition, EffectContext.Snapshot(after, source.Controller, source.Id) with { Subject = subject }) == true;
                var others = result.Others?.Where(x => Holds(x)).ToImmutableList();
                if (Holds(result.Subject))
                    result = result with { Others = others };
                else if (others is { Count: > 0 })
                    result = result with { Subject = others[0], Others = others.RemoveAt(0) };
                else
                    continue;
            }
            if (result is { Fires: true })
                return result;
        }

        return null;
    }

    /// <summary>"Whenever a +1/+1 counter is put on …", "when the third plan counter is put on this": the kind, and with "Nth" the count just reached.</summary>
    /// <summary>
    /// "Whenever an opponent puts one or more counters on a creature they control, they put the same number and kind of counters on
    /// this creature": the kind put, written into the ability that triggered.
    /// </summary>
    static TriggeredAbility OfThatKind(TriggeredAbility ability, GameEvent evt)
    {
        if (evt is not CountersChanged { Kind: var kind })
            return ability;
        return ability.Effect switch
        {
            PutCounters { Counters: { Kind: ThatKind } counters } put => ability with { Effect = put with { Counters = counters with { Kind = kind } } },
            Optional { Effect: PutCounters { Counters: { Kind: ThatKind } counters } put } may => ability with { Effect = may with { Effect = put with { Counters = counters with { Kind = kind } } } },
            _ => ability,
        };
    }

    public const string ThatKind = "ThatKind";

    static bool CountersFit(CounterSpec wanted, CountersChanged put, GameState after)
    {
        if (Game.IsMarkerCounter(put.Kind))
            return false;
        if (wanted is null)
            return true;
        if (wanted.Kind is { } kind && kind != put.Kind)
            return false;
        if (wanted.Prefix == "Nth" && wanted.Count is Fixed { Value: var nth })
        {
            var now = after.Object(put.Object)?.CountersOf(put.Kind) ?? 0;
            return now >= nth && now - put.Delta < nth;
        }
        return true;
    }

    /// <summary>"Whenever a source deals damage to this creature", "… to an opponent": whom the trigger says the damage is dealt to.</summary>
    static bool DealtTo(Selector other, DamageDealt damage, GameObject source, GameState state) =>
        other switch
        {
            // "To you or a permanent you control": to either.
            Union { Members: var members } => members.Any(x => DealtTo(x, damage, source, state)),
            ObjectSelector { Filter: { } filter } => damage.Target.Object is { } hit && state.Object(hit) is { } permanent && Filters.Matches(state, filter, permanent, source.Controller, source.Id),
            Self => damage.Target.IsObject && damage.Target.Object == source.Id,
            PlayerSelector { Kind: PlayerKind.You } => damage.Target.IsPlayer && damage.Target.Player == source.Controller,
            PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.YourOpponents } => damage.Target.IsPlayer && damage.Target.Player != source.Controller,
            _ => true,
        };

    /// <summary>
    /// Where a source that deals damage is judged: "whenever an instant or sorcery spell you control deals damage" is
    /// about a spell, on the stack as it resolves; anything else, as a permanent.
    /// </summary>
    static Zone DealerZone(ObjectId dealer, GameState state) =>
        state.Object(dealer)?.Zone == Zone.Stack ? Zone.Stack : Zone.Battlefield;

    /// <summary>Whether an attacker attacks what the trigger names (508.1b), as declared: "attacks you", "a player", "a planeswalker you control", "a battle".</summary>
    static bool AttacksAs(string name, ObjectId id, GameObject source, GameState after)
    {
        if (Game.AttackTargetOf(after, after.Object(id)) is not { } at)
            return false;
        return name switch
        {
            "AttacksYou" => at.Player == source.Controller,
            "AttacksAnOpponent" => at.IsPlayer && at.Player != source.Controller,
            "AttacksAPlayer" or "AttacksAPlayerAlone" => at.IsPlayer,
            // "Whenever a creature attacks enchanted player": the player the curse is attached to.
            "AttacksEnchantedPlayer" => at.IsPlayer && at.Player == source.AttachedToPlayer,
            // "Whenever this creature attacks the player with the most life or tied for most life".
            "AttacksThePlayerWithTheMostLife" => at.Player is { } attacked && after.PlayersInGame.All(p => after.Player(p).Life <= after.Player(attacked).Life),
            // "Whenever equipped creature attacks the monarch".
            "AttacksTheMonarch" => at.Player is { } crowned && after.Monarch == crowned,
            "AttacksYouOrAPlaneswalkerYouControl" => at.Player == source.Controller || OfType("Planeswalker", at, after) && after.Object(at.Object.Value).Controller == source.Controller,
            "AttacksAnOpponentOrTheirPlaneswalker" => at.IsPlayer && at.Player != source.Controller || OfType("Planeswalker", at, after) && after.Object(at.Object.Value).Controller != source.Controller,
            "AttacksAPlaneswalker" => OfType("Planeswalker", at, after),
            "AttacksABattle" => OfType("Battle", at, after),
            _ => false,
        };
    }

    /// <summary>Whether <paramref name="target"/> is a permanent of the card type (a planeswalker, a battle); false with no type named.</summary>
    static bool OfType(string type, TargetRef target, GameState state) =>
        type is not null && target.Object is { } id && state?.Object(id) is { } obj && Characteristics.Of(state, obj).Types.Contains(type);

    static bool Recipient(string name, DamageDealt damage, GameObject source, GameState state) =>
        name switch
        {
            "DealsDamageToAPlayer" => damage.Target.IsPlayer,
            // "Whenever this creature deals damage to a player or planeswalker."
            "DealsDamageToAPlayerOrPlaneswalker" => damage.Target.IsPlayer || OfType("Planeswalker", damage.Target, state),
            "DealsDamageToAnOpponent" => damage.Target.IsPlayer && damage.Target.Player != source.Controller,
            "DealsDamageToAnOpponentOrBattle" => damage.Target.IsPlayer ? damage.Target.Player != source.Controller
                : state.Object(damage.Target.Object.Value)?.Card.Types.Contains("Battle") == true,
            "DealsDamageToYou" => damage.Target.Player == source.Controller,
            "DealsDamageToACreature" => damage.Target.IsObject && state.Object(damage.Target.Object.Value)?.Card.IsCreature == true,
            _ => true,
        };

    /// <summary>Whether the trigger's subject describes <paramref name="id"/>: the source itself, or a filter it matches.</summary>
    static Matched Subject(ObjectEvent trigger, ObjectId id, GameObject source, GameState after, GameState before, Selector under = null, Zone judgedIn = Zone.Battlefield)
    {
        var state = after.Object(id) is not null ? after : before;
        var obj = state?.Object(id) ?? before?.Object(id);
        if (obj is null)
            return null;

        bool fits;
        switch (trigger.Subject)
        {
            case Self:
            case null:
                fits = id == source.Id;
                break;
            case ObjectSelector selector:
            {
                var lookback = before?.Object(id) ?? obj;
                var zoneless = selector.Filter is null ? null : selector.Filter with { Zone = null };
                // What left the battlefield is judged as it last was there alone ("a creature you control without flying
                // dies" isn't a creature that had a flying counter, nor one another player controlled).
                var left = before?.Object(id) is { Zone: Zone.Battlefield } && obj.Zone != Zone.Battlefield && judgedIn == Zone.Battlefield;
                fits = Filters.Matches(before ?? after, zoneless, lookback with { Zone = judgedIn }, source.Controller, source.Id, selector.Other ? source.Id : null)
                    || !left && Filters.Matches(after, zoneless, obj with { Zone = judgedIn }, source.Controller, source.Id, selector.Other ? source.Id : null);
                if (fits && selector.Other && id == source.Id)
                    fits = false;
                // "When enchanted creature dies", "whenever equipped creature attacks": the one this permanent is attached to
                // (as it was before the event, since an attachment comes off what leaves the battlefield).
                if (fits && selector.Quantifier == Quantifier.Attached)
                    fits = (before ?? after).Object(source.Id)?.AttachedTo == id || after.Object(source.Id)?.AttachedTo == id;
                break;
            }
            case PinnedTargets pinned:
                fits = pinned.Refs.Contains(TargetRef.Of(id));
                break;
            case Union union:
                fits = union.Members.Any(member => Subject(trigger with { Subject = member }, id, source, after, before, under, judgedIn)?.Fires == true);
                break;
            // "When the chosen creature leaves the battlefield": what another of the permanent's abilities chose (Game.Linked).
            case Reference named when Game.Linked(named, EffectContext.Snapshot(before ?? after, source.Controller, source.Id)) is { } linked:
                fits = linked.Contains(TargetRef.Of(id));
                break;
            default:
                return null;
        }

        // ("When it dies under your control this turn" (Desperate Measures): who controlled it as it left; in the graveyard it is its owner's.)
        var whose = obj.Zone != Zone.Battlefield && before?.Object(id) is { Zone: Zone.Battlefield } had ? had.Controller : obj.Controller;
        if (fits && (under ?? trigger.UnderControlOf) is PlayerSelector controller)
            fits = controller.Kind switch
            {
                PlayerKind.You => whose == source.Controller,
                PlayerKind.EachOpponent or PlayerKind.AnyOpponent => whose != source.Controller,
                _ => true,
            };

        return new Matched(fits, TargetRef.Of(id));
    }

    /// <summary>
    /// A trigger about the things one event names (the attackers of a declaration, the blockers): for each of them it
    /// fits; "whenever one or more creatures you control attack" once, with how many did as its amount.
    /// </summary>
    static Matched AttackTogether(AttackersDeclared declared, GameObject source, ObjectId leader, GameState state, ObjectSelector group, Bound bound)
    {
        if (!declared.Attackers.Contains(leader))
            return null;
        var ctx = EffectContext.Snapshot(state, source.Controller, source.Id);
        var others = declared.Attackers.Count(id => id != leader && state.Object(id) is { } attacker
            && Filters.Matches(state, group.Filter, attacker, source.Controller, source.Id, ctx: ctx));
        return Quantities.Evaluate(bound.Value, ctx) is { } threshold && Filters.Compare(others, bound.Comparison, threshold)
            ? new Matched(true, TargetRef.Of(leader))
            : null;
    }

    static Matched AnySubject(ObjectEvent trigger, IEnumerable<ObjectId> ids, GameObject source, GameState after)
    {
        var all = ids.Select(id => Subject(trigger, id, source, after, null)).Where(x => x is { Fires: true }).ToList();
        if (all.Count == 0)
            return null;
        var rest = all.Skip(1).Where(x => x.Subject is not null).Select(x => x.Subject.Value).ToImmutableList();
        return trigger.Subject is ObjectSelector { Count: Special { Kind: "OneOrMore" } }
            ? all[0] with { Amount = all.Count, Others = rest }
            : all[0] with { Others = rest };
    }
}
