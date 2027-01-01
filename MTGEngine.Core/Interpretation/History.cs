namespace MTGEngine.Core;

/// <summary>
/// "If a creature died this turn", "if you've cast another spell this turn", "if no spells were cast last turn",
/// "target creature that was dealt damage this turn": conditions over what happened, read from the events the state
/// keeps for this turn and the last (<see cref="GameState.ThisTurnEvents"/>).
/// </summary>
public static class History
{
    /// <summary>The events the state keeps as the turn's history.</summary>
    public static bool Kept(GameEvent evt) =>
        // (A permission given, "the next sorcery spell you cast this turn …", for the spells cast after it: Game.NextSpellsSpent.)
        evt is SpellCast or Triggered { Item.Targets.Count: > 0 } or PlayRestricted or ChoiceMade { Prompt: Game.GuessedOrPiled } or ChoiceMade { Prompt: ['C', 'a', 's', 't', 'P', 'e', 'r', 'T', 'y', 'p', 'e', ':', ..] } or BlockersDeclared or EnteredBlocking or BecameBlocked or BecameUnblocked or AttackersAvailable or Drew { Card: not null } or Discarded or Sacrificed or LifeChanged or DamageDealt or ZoneMoved or AttackersDeclared or Scryed or LandPlayed or Milled or LibrarySearched or CastOptionsChosen or CountersChanged or AbilityActivated or Crewed or Countered or Destroyed or KeywordActionTaken { Keyword: "Exert" or "Exploit" or "Fight" or "Waterbend" or "Earthbend" or "Firebend" or "Airbend" or "Foretell" } or StepBegan { Step: Step.BeginCombat } or TurnBeganWith or Tapped or Regenerated or ControlChanged or CumulativeUpkeepPaid or TappedForMana or Ventured or ChoiceMade { Prompt: "flip" } or TurnedFace { FaceDown: false } or ManaAdded { Source: not null } or EnergyChanged { Delta: < 0 };

    /// <summary>What <paramref name="id"/> is on the battlefield, or was as it last left it: a token that has since ceased to exist too.</summary>
    static GameObject AsItWas(GameState state, ObjectId id) =>
        state.Object(id) is { Zone: Zone.Battlefield } live ? live : state.LastKnownOf(id) ?? state.Object(id);

    static bool IsFaceDown(Qualifier qualifier) => qualifier is { Quality: "FaceDown", Negated: false };

    /// <summary>Whether what died was a creature as it did: a token, or a land or vehicle that was one then, and not a creature card that wasn't.</summary>
    static bool DiedACreature(GameState state, ObjectId id) =>
        state.LastKnownTraitsOf(id)?.IsCreature ?? ((state.LastKnownOf(id) ?? state.Object(id)) is { } was && Characteristics.Of(state, was with { Zone = Zone.Battlefield }).IsCreature);

    /// <summary>What happened since the last combat phase of the turn began ("this combat").</summary>
    static ImmutableList<GameEvent> SinceCombatBegan(ImmutableList<GameEvent> events) =>
        events.FindLastIndex(x => x is StepBegan { Step: Step.BeginCombat }) is >= 0 and var began ? events.GetRange(began, events.Count - began) : events;

    /// <summary>Whether another creature than this one blocked an attacker this combat, even if it has left since (Balduvian Warlord).</summary>
    public static bool BlockedByAnother(GameState state, ObjectId attacker, ObjectId blocker) =>
        SinceCombatBegan(state.ThisTurnEventList).Any(x => x is BlockersDeclared declared && declared.Blocks.Any(b => b.Attacker == attacker && b.Blocker != blocker)
            || x is EnteredBlocking entered && entered.Attacker == attacker && entered.Object != blocker);

    /// <summary>Whether an attacking creature was blocked this combat, even if its blockers have since left.</summary>
    public static bool WasBlocked(GameState state, ObjectId attacker) =>
        state.Object(attacker) is { Attacking: true }
        && state.ThisTurnEventList.LastOrDefault(x => x is BlockersDeclared declared && declared.Blocks.Any(b => b.Attacker == attacker) || x is BecameBlocked made && made.Attacker == attacker
            || x is BecameUnblocked unmade && unmade.Attacker == attacker
            // (In an additional combat phase nothing has blocked it yet, whatever did in the one before.)
            || x is StepBegan { Step: Step.BeginCombat }) is not (null or BecameUnblocked or StepBegan);

    public static readonly ImmutableHashSet<string> NamedEvents =
    [
        "CastOrActivatedFromAGraveyard", "YouAttacked", "YouAttackedAPlayer", "YouDidntAttack", "CreatureDied", "PermanentLeft", "OilCounterRemovedFromYoursOrOiledPermanentToGraveyard", "YouGainedLife", "YouLostLife", "OpponentLostLife", "YouGainedOrLostLife",
        "YouDidntLoseLife", "CastAnotherSpell", "YouScriedOrSurveilled", "YouSurveilled", "YouDidntPlayLand", "YouPlayedOrCastNotFromHand", "YouDescended", "SpellWasWarped", "YouCommittedCrime",
        "YouCreatedTokens", "ThreeCardsToYourGraveyardFromElsewhere", "CompletedTombOfAnnihilation", "YouDidntAddManaWithThisThisTurn", "PermanentEnteredFaceDownOrTurnedFaceUpThisTurn", "DiscardedCardSharingTypeWithYours", "LastExiledCardIsNonlandAndLibraryNonEmpty", "LastExiledSharesNameWithOtherExiledWithThis", "ThisAttackedThemThisTurn",
    ];

    public static readonly ImmutableHashSet<string> PlayerActions =
    [
        "Cast", "DidntCast", "Discarded", "Drew", "Cycled", "Sacrificed", "GainedLife", "LostLife", "WasDealtDamage", "WasDealtNoncombatDamage", "WasDealtCombatDamage", "AttackedWith", "CompletedADungeon",
        "Attacked", "Played", "SearchedLibrary", "CardsLeftGraveyard", "WasDealtDamageAmount", "WasDealtCombatDamageAmount", "TappedForMana", "ActivatedLoyaltyAbility", "AttackedYou",
    ];

    public static readonly ImmutableHashSet<string> ObjectEvents =
    [
        "Died", "Entered", "EntersTheBattlefield", "EnteredUnderYourControl", "CameUnderYourControl", "AttackedYou", "Attacked", "DidntAttack", "WasDealtDamage", "WasDealtNoncombatDamage", "DealtCombatDamageToYou", "DealtDamage", "DealtDamageToYou",
        "PutThere", "PutThereFromTheBattlefield", "PutThereFromTheLibrary", "PutThereFromElsewhere", "Blocked", "AttackedOrBlocked", "LeftTheBattlefield", "CountersPut", "DealtDamageToAnOpponent", "WasBlocked", "Discarded",
        "Attacks", "Blocks", "Cast", "DidntDealCombatDamageToACreature", "WasntDealtDamage", "DidntEnter", "EnteredFromYourGraveyard", "EntersFromYourGraveyard", "EntersFromYourLibrary",
        "DealsCombatDamageToAnOpponent", "DealtCombatDamageToAPlayer", "DealtCombatDamage", "IsPutIntoExile", "BlockedOrWasBlockedBy", "WasBlockedBy", "PutIntoZone", "PutIntoZoneFromTheBattlefield", "SourceDealtDamage", "CrewsAVehicle",
        "SaddlesAMount", "Countered", "Destroyed", "Sacrificed", "Exerted", "Regenerated", "SourceDealtDamageToYou", "CouldAttack", "WasDealtExcessDamage", "AttackedABattle",
        "DidntAttackOrEnter", "Milled", "WasTurnedFaceUp", "EntersFromAGraveyard", "EntersFromExile", "DealtDamageToAnotherCreature",
    ];

    /// <summary>
    /// The spans a history condition may look over besides the turn's: "since your last upkeep" (Wiitigo), and "previously"
    /// (as long as the source has been the object it is: "target opponent previously dealt damage by it").
    /// </summary>
    public static readonly ImmutableHashSet<string> GameSpans = ["SinceYourLastUpkeep", "SinceYourLastTurnEnded", "Previously", "ThisGame"];

    /// <summary>What "… this way" can ask of an object: "creatures that died this way", "forests put onto the battlefield this way", "if this creature deals damage to you this way".</summary>
    public static readonly ImmutableHashSet<string> ThisWayObjectEvents = ["Died", "Destroyed", "Discarded", "Exiled", "Entered", "EntersTheBattlefield", "DealtDamageToYou", "EnteredFromYourGraveyard", "EntersFromYourGraveyard", "EntersFromYourLibrary", "EntersFromAGraveyard", "EntersFromExile"];

    /// <summary>Whether <see cref="Evaluate"/> can answer this condition.</summary>
    public static readonly ImmutableHashSet<string> ThisWayActions = ["Discard", "Discarded", "Sacrifice", "Sacrificed", "Cast", "Exile", "Exiled", "Mill", "Milled", "Reveal", "Revealed", "SearchedLibrary"];

    public static bool Supported(Happened happened) =>
        happened is { Span: "ThisWay", Event: PlayerAction { Action: var thisWay } } && ThisWayActions.Contains(thisWay) ||
        happened is { Span: "ThisWay", Event: ObjectEvent { ByController: null, Events: var wayEvents } } && wayEvents.All(ThisWayObjectEvents.Contains) ||
        (happened.Span is "ThisTurn" or "LastTurn" or "ThisCombat" or "DuringYourLastTurn" or "DuringItsControllersLastTurn" or null || GameSpans.Contains(happened.Span)
            || happened is { Span: "DuringTheirLastTurn", Event: PlayerAction }) && happened.Event switch
        {
            NamedEvent named => NamedEvents.Contains(named.Kind),
            PlayerAction action => PlayerActions.Contains(action.Action) && (!action.FromHand || action.Action is "Cast" or "DidntCast"),
            PlayerEvent playerEvent => playerEvent.Event is "IsDealtDamage" or "LosesLife" or "LostLife" or "GainsLife" or "GainedLife" or "Waterbends" or "Earthbends" or "Firebends" or "Airbends",
            ObjectEvent objectEvent => objectEvent.Events.All(ObjectEvents.Contains),
            // "That attacked or blocked this turn": either of two things asked of the same object.
            EitherEvent either => either.Events.Count > 0 && either.Events.All(x => Supported(happened with { Event = x })),
            // "As long as you've put one or more +1/+1 counters on a creature this turn."
            EffectEvent { Effect: PutCounters { Objects: ObjectSelector or Self, Counters: not null } } => true,
            _ => false,
        };

    public static bool? Evaluate(Happened happened, EffectContext ctx)
    {
        if (!Supported(happened))
            return null;
        var state = ctx.State;
        var events = happened.Span switch
        {
            "LastTurn" => state.LastTurnEventList,
            "ThisCombat" => SinceCombatBegan(state.ThisTurnEventList),
            "DuringYourLastTurn" => state.LastTurnEventsOf(ctx.Controller),
            // "If a player attacked you during their last turn": each player asked about, in their own most recent turn.
            "DuringTheirLastTurn" => happened.Event is PlayerAction { Player: var whose }
                ? (whose is null ? state.PlayersInGame.ToImmutableList() : Resolver.Players(whose, ctx)).SelectMany(state.LastTurnEventsOf).ToImmutableList()
                : ImmutableList<GameEvent>.Empty,
            "DuringItsControllersLastTurn" => happened.Event is ObjectEvent { Subject: var its } && Subjects(its, ctx).FirstOrDefault() is { } about && state.Object(about) is { } whose ? state.LastTurnEventsOf(whose.Controller) : ImmutableList<GameEvent>.Empty,
            "SinceYourLastUpkeep" => SinceLastUpkeep(state, ctx.Controller),
            "SinceYourLastTurnEnded" => SinceLastTurnEnded(state, ctx.Controller),
            "Previously" => SinceItBecame(state, ctx.Source),
            "ThisGame" => state.GameEventList,
            // "As long as they haven't dealt combat damage yet" (Ruric Thar, Magecrusher), "as long as it hasn't dealt damage yet" (Karakyk Guardian): since this permanent entered.
            null when happened.Event is ObjectEvent { Subject: Self, Events: ["DealtCombatDamage" or "DealtDamage"] } => SinceItBecame(state, ctx.Source),
            _ => state.ThisTurnEventList,
        };
        var you = ctx.Controller;

        if (happened.Event is EitherEvent either)
        {
            var each = either.Events.Select(x => Evaluate(happened with { Event = x }, ctx)).ToList();
            return each.Any(x => x == true) ? true : each.All(x => x == false) ? false : null;
        }
        // "As long as you've put one or more +1/+1 counters on this creature this turn".
        if (happened.Event is EffectEvent { Effect: PutCounters { Objects: Self, Counters: var own } })
            return events.OfType<CountersChanged>().Any(x => x.Delta > 0 && x.Object == ctx.Source && (own.Kind is not { } wanted || wanted == x.Kind) && (x.By is null || x.By == you));
        if (happened.Event is EffectEvent { Effect: PutCounters { Objects: ObjectSelector onto, Counters: var put } })
            return events.OfType<CountersChanged>().Any(x => x.Delta > 0 && (put.Kind is not { } kind || kind == x.Kind) && (x.By is null || x.By == you)
                && (state.Object(x.Object) ?? state.LastKnownOf(x.Object)) is { } given && Filters.Matches(state, (onto.Filter ?? new ObjectFilter()) with { Zone = null }, given with { Zone = Zone.Battlefield }, you, ctx.Source));

        // "As long as you've completed a dungeon": at any point in the game.
        if (happened.Event is PlayerAction { Action: "CompletedADungeon" } completed)
            return Resolver.Players(completed.Player ?? new PlayerSelector(PlayerKind.You), ctx).Any(p => state.Player(p).DungeonsCompleted > 0);

        // "If you discard a creature card this way": among what the step before affected.
        if (happened is { Span: "ThisWay", Event: PlayerAction thisWay })
        {
            if (thisWay.Action == "SearchedLibrary")
                // "Each player who searched their library this way": that player did (one who declined the search doesn't shuffle).
                return thisWay.Player is Reference { Text: "who" } && ctx.Subject is { Player: { } asked } ? ctx.Game?.SearchersThisWay.Contains(asked) : ctx.Game?.SearchedThisWay;
            // "If you exiled a land card this way, create a Dinosaur. If you exiled a nonland card this way, …" (Bonehoard Dracosaur): of the
            // cards exiled, where a step since made or did something else.
            var done = ctx.Affected ?? ctx.Last ?? [];
            if (done.Count > 0 && ctx.Binds.GetValueOrDefault(Interpreter.ThisWayKey(Verb(thisWay.Action) + "ThisWay")) is { } earlier && !earlier.Any(done.Contains))
                done = earlier;
            static string Verb(string action) => action switch { "Exile" => "Exiled", "Sacrifice" => "Sacrificed", "Discard" => "Discarded", "Mill" => "Milled", "Destroy" => "Destroyed", _ => action };
            var pool = done.Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)).Where(x => x is not null).ToList();
            // "Each player who sacrificed a plains this way": what it was as it was sacrificed (a forest that was a plains then).
            if (thisWay.Action is "Sacrifice" or "Sacrificed")
                pool = pool.Select(x => x.Zone != Zone.Battlefield && state.LastKnownOf(x.Id) is { } was ? was with { Zone = Zone.Battlefield } : x).ToList();
            // "Each player who didn't discard a creature card this way": only the cards that player owns count for them.
            // (But "if you exiled a card this way", of a card from anyone's graveyard, asks what you did and not whose it was: Ardyn, the Usurper.)
            var yours = thisWay is { Player: PlayerSelector { Kind: PlayerKind.You }, Action: "Exile" or "Exiled" or "Reveal" or "Revealed" };
            if (!yours && thisWay.Player is not null && Resolver.Players(thisWay.Player, ctx) is { Count: > 0 } whose)
                pool = pool.Where(x => whose.Contains(x.Owner)).ToList();
            var matching = thisWay.What is ObjectSelector { Filter: var wanted } ? pool.Count(x => Resolver.PoolMatches(wanted ?? new ObjectFilter(), x, ctx)) : pool.Count;
            return thisWay.Count is { } needed ? Holds(matching, needed, ctx) : matching > 0;
        }

        // "Creatures that died this way", "forests put onto the battlefield this way": among what the step before affected.
        if (happened is { Span: "ThisWay", Event: ObjectEvent way } && !way.Events.Any(x => x is "EnteredFromYourGraveyard" or "EntersFromYourGraveyard" or "EntersFromYourLibrary" or "EntersFromAGraveyard" or "EntersFromExile"))
        {
            var affected = (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToList();
            var subjects = way.Subject is null ? (ctx.Subject is { IsObject: true } tested ? [tested.Object.Value] : affected) : Subjects(way.Subject, ctx).ToList();
            return way.Events.Any(name => name switch
            {
                "Died" => subjects.Any(id => affected.Contains(id) && state.ThisTurnEventList.OfType<ZoneMoved>().Any(x => x.Object == id && x is { From: Zone.Battlefield, To: Zone.Graveyard })),
                "Destroyed" => subjects.Any(id => affected.Contains(id) && state.Object(id) is not { Zone: Zone.Battlefield }),
                "Entered" or "EntersTheBattlefield" => subjects.Any(id => affected.Contains(id) && state.Object(id) is { Zone: Zone.Battlefield }),
                // "If this creature deals damage to you this way": damage since the ability began to resolve.
                "DealtDamageToYou" => ctx.Game is { } game && DamageThisResolution(game).Any(x => x.Source is { } dealer && subjects.Contains(dealer) && x.Target.Player == you),
                _ => false,
            });
        }

        switch (happened.Event)
        {
            case NamedEvent named:
            {
                int Life(Func<PlayerId, bool> who, Func<int, bool> delta) => events.OfType<LifeChanged>().Count(x => who(x.Player) && delta(x.Delta));
                return named.Kind switch
                {
                    // "If you've cast a spell from a graveyard or activated an ability of a card in a graveyard this turn".
                    "CastOrActivatedFromAGraveyard" => events.OfType<AbilityActivated>().Any(x => x.InGraveyard && x.Item.Controller == you)
                        || events.OfType<SpellCast>().Any(x => x.Item.Controller == you && x.Item.Spell is { } cast && events.OfType<ZoneMoved>().LastOrDefault(m => m.Object == cast && m.To == Zone.Stack) is { From: Zone.Graveyard }),
                    "YouAttacked" => events.OfType<AttackersDeclared>().Any(x => x.Player == you && x.Attackers.Count > 0),
                    // "For each opponent you attacked": the player, not only a planeswalker of theirs.
                    "YouAttackedAPlayer" => events.OfType<AttackersDeclared>().Any(x => x.Player == you && x.Attackers.Any(a => x.Targets is null || !x.Targets.TryGetValue(a, out var at) || at.IsPlayer)),
                    "YouDidntAttack" => !events.OfType<AttackersDeclared>().Any(x => x.Player == you && x.Attackers.Count > 0),
                    "CreatureDied" => events.OfType<ZoneMoved>().Any(x => x is { From: Zone.Battlefield, To: Zone.Graveyard } && DiedACreature(state, x.Object)),
                    "PermanentLeft" => events.OfType<ZoneMoved>().Any(x => x.From == Zone.Battlefield && (x.LeftController ?? state.Object(x.Object)?.Owner) == you),
                    // "If an oil counter was removed from a permanent you controlled this turn or a permanent with an oil counter on
                    // it was put into a graveyard this turn": as each was then.
                    "OilCounterRemovedFromYoursOrOiledPermanentToGraveyard" =>
                        events.OfType<CountersChanged>().Any(x => x is { Kind: "oil", Delta: < 0 } && (state.Object(x.Object) is { Zone: Zone.Battlefield } live ? live : state.LastKnownOf(x.Object))?.Controller == you)
                        || events.OfType<ZoneMoved>().Any(x => x is { From: Zone.Battlefield, To: Zone.Graveyard } && state.LastKnownOf(x.Object)?.CountersOf("oil") > 0),
                    "YouGainedLife" => Life(p => p == you, d => d > 0) > 0,
                    "YouLostLife" => Life(p => p == you, d => d < 0) > 0,
                    "OpponentLostLife" => Life(p => p != you, d => d < 0) > 0,
                    "YouGainedOrLostLife" => Life(p => p == you, d => d != 0) > 0,
                    "YouDidntLoseLife" => Life(p => p == you, d => d < 0) == 0,
                    "CastAnotherSpell" => events.OfType<SpellCast>().Any(x => x.Item.Controller == you && x.Item.Spell != ctx.Source),
                    "YouSurveilled" => events.OfType<Scryed>().Any(x => x.Player == you && x.Surveil),
                    "YouScriedOrSurveilled" => events.OfType<Scryed>().Any(x => x.Player == you),
                    "YouDidntPlayLand" => !events.OfType<LandPlayed>().Any(x => x.Player == you),
                    // "If you've played a land or cast a spell this turn from anywhere other than your hand": a land played from
                    // elsewhere, or a card of yours put on the stack from elsewhere (cast; a copy is put there from nowhere).
                    "YouPlayedOrCastNotFromHand" => events.OfType<LandPlayed>().Any(x => x.Player == you && x.From != Zone.Hand)
                        || events.OfType<ZoneMoved>().Any(x => x.To == Zone.Stack && x.Controller == you && x.From is not (Zone.Hand or Zone.Command)),
                    "YouDescended" => events.OfType<ZoneMoved>().Any(x => x.To == Zone.Graveyard && state.Object(x.Object) is { } card && card.Owner == you && card.Card.IsPermanentCard),
                    "SpellWasWarped" => events.OfType<CastOptionsChosen>().Any(x => x.Options.Contains("Warped")),
                    // "The first time you would create one or more tokens each turn": a token has entered under your control from
                    // nowhere (one that has since ceased to exist is known no longer, and was a token).
                    "YouCreatedTokens" => events.OfType<ZoneMoved>().Any(x => x is { From: Zone.Command, To: Zone.Battlefield } && x.Controller == you
                        && (state.Object(x.Object) ?? state.LastKnownOf(x.Object)) is null or { IsToken: true }),
                    // "If three or more cards were put into your graveyard from anywhere other than the battlefield this turn".
                    "ThreeCardsToYourGraveyardFromElsewhere" => events.OfType<ZoneMoved>().Count(x => x.To == Zone.Graveyard && x.From is not (Zone.Battlefield or Zone.Graveyard)
                        && (state.Object(x.Object) ?? state.LastKnownOf(x.Object)) is { IsToken: false } put && put.Owner == you) >= 3,
                    // A crime: targeting an opponent, something they control, or a card in their graveyard with a spell or ability.
                    "YouCommittedCrime" => events.Select(x => x switch { SpellCast cast => cast.Item, AbilityActivated activated => activated.Item, Triggered triggered => triggered.Item, _ => null }).Where(x => x is not null)
                        .Any(item => item.Controller == you && item.Targets.Any(t => Triggers.Victim(t, you, state))),
                    "CompletedTombOfAnnihilation" => state.Player(you).CompletedDungeonNames?.Contains(Game.TombOfAnnihilation) == true,
                    "YouDidntAddManaWithThisThisTurn" => !events.OfType<ManaAdded>().Any(m => m.Player == you && m.Source == ctx.Source),
                    "PermanentEnteredFaceDownOrTurnedFaceUpThisTurn" =>
                        events.OfType<ZoneMoved>().Any(z => z.To == Zone.Battlefield && z.Controller == you && (state.Object(z.Object) ?? state.LastKnownOf(z.Object))?.FaceDown == true)
                        || events.OfType<TurnedFace>().Any(f => !f.FaceDown && (state.Object(f.Object) ?? state.LastKnownOf(f.Object))?.Controller == you),
                    "DiscardedCardSharingTypeWithYours" =>
                        ctx.Subject is { IsPlayer: true } testedOpp
                        && (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)).Where(x => x is not null).ToList() is var discardedCards
                        && discardedCards.FirstOrDefault(c => c.Owner == you) is { } yourCard
                        && discardedCards.Any(c => c.Owner == testedOpp.Player.Value && c.Card.Types.Overlaps(yourCard.Card.Types)),
                    "LastExiledCardIsNonlandAndLibraryNonEmpty" =>
                        state.Player(you).Library.Count > 0
                        && (ctx.Affected ?? ctx.Last ?? []) is { Count: > 0 } exiledList
                        && exiledList[^1] is { IsObject: true } lastExiled
                        && state.Object(lastExiled.Object.Value) is { } lastObj && !lastObj.Card.IsLand,
                    // "Each player this creature attacked this turn loses the game": the player judged, as one this ability's source attacked.
                    "ThisAttackedThemThisTurn" =>
                        ctx.Subject is { IsPlayer: true } attackedWho && ctx.Source is { } attacker
                        && events.OfType<AttackersDeclared>().Any(a => a.Attackers.Contains(attacker) && a.Targets?.GetValueOrDefault(attacker) is { IsPlayer: true } aimed && aimed.Player == attackedWho.Player),
                    "LastExiledSharesNameWithOtherExiledWithThis" =>
                        ctx.Source is { } pactSource
                        && (ctx.Affected ?? ctx.Last ?? []) is { Count: > 0 } pactList
                        && pactList[^1] is { IsObject: true } pactLast
                        && state.Object(pactLast.Object.Value) is { } pactObj
                        && ExileLinks.Of(state, pactSource, ctx).Any(l => l.Card != pactObj.Id && state.Object(l.Card) is { } earlier && Filters.SameName(pactObj, earlier)),
                    _ => null,
                };
            }

            case PlayerAction action:
            {
                var players = action.Player is null ? state.PlayersInGame.ToImmutableList() : Resolver.Players(action.Player, ctx);
                if (players.Count == 0)
                    players = state.PlayersInGame.ToImmutableList();
                // "If an opponent was dealt 7 or more damage this turn": the damage dealt to one of them, added up. "If it has dealt 10 or
                // more damage to that player this turn" (What: Self): only what the ability's source dealt.
                if (action.Action is "WasDealtDamageAmount" or "WasDealtCombatDamageAmount")
                    return players.Any(p => Holds(events.OfType<DamageDealt>().Where(x => x.Target.IsPlayer && x.Target.Player == p && (x.Combat || action.Action == "WasDealtDamageAmount")
                        && (action.What is not Self || x.Source == ctx.Source)).Sum(x => x.Amount), action.Count, ctx));
                // "If a player lost 4 or more life this turn" (Knight of the Ebon Legion): one player's loss, not everyone's added up.
                if (action.Action is "LostLife" or "GainedLife" && action.Count is { } each && players.Count > 1
                    && action.Player is PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent })
                    return players.Any(p => Holds(events.OfType<LifeChanged>().Where(x => x.Player == p && (action.Action == "LostLife" ? x.Delta < 0 : x.Delta > 0)).Sum(x => Math.Abs(x.Delta)), each, ctx));
                // ("During any turn you attacked with this creature": What is Self, only the ability's source.)
                bool Is(ObjectId id, Zone zone, bool ignoreOther = false) => action.What is Self ? id == ctx.Source : action.What is not ObjectSelector selector || (zone == Zone.Battlefield ? AsItWas(state, id) : state.Object(id)) is { } obj && Filters.Matches(state, selector.Filter with { Zone = null }, obj with { Zone = zone }, you, ctx.Source, !ignoreOther && selector.Other ? ctx.Source : null, ctx: ctx);
                var resolvingId = ctx.Game?.ResolvingItem ?? -1;
                // A spell asking about spells cast leaves itself out ("if you've cast another spell this turn"); a permanent's
                // ability counts the spell it was (Village Ironsmith cast last turn: a spell was cast, it doesn't transform).
                // "It enters with two +1/+1 counters if you've cast two or more spells this turn" (Effortless Master): a number of them
                // has the spell it still is among them.
                bool ExcludesItself() => action.What is ObjectSelector { Other: true } || action.Count is null && (ctx.Source is not { } source || state.Object(source) is not { Zone: not Zone.Stack });
                bool IsSpell(SpellCast x, bool ignoreOther = false) => action.What is Self ? x.Item.Spell == ctx.Source : action.What is not ObjectSelector selector
                    || state.AsCast(x) is { } obj && Filters.Matches(state, selector.Filter with { Zone = null }, obj with { Zone = Zone.Stack }, you, ctx.Source, !ignoreOther && selector.Other ? ctx.Source : null, ctx: ctx);
                // "If a player cast two or more spells last turn" (the werewolves' transforming back): one player's spells, not
                // everyone's added up (Moonscarred Werewolf transformed with one spell cast by each player).
                if (action.Action == "Cast" && action.Count is { } eachCast && players.Count > 1 && happened.Span != "ThisGame"
                    && action.Player is PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent })
                    return players.Any(p => Holds(events.OfType<SpellCast>().Count(x => x.Item.Controller == p && x.Item.Spell is { } spell
                        && (spell != ctx.Source || !ExcludesItself()) && IsSpell(x)
                        && (!action.FromHand || events.OfType<CastOptionsChosen>().Any(o => o.Spell == spell && o.Options.Contains("FromHand")))), eachCast, ctx));
                var count = action.Action switch
                {
                    // "If you haven't cast a spell from your hand this turn": the cast's options say where it was cast from.
                    // For ThisGame ("cast another spell named {this} this game"), exclude the currently resolving stack item
                    // rather than ctx.Source's ObjectId so recasting the same physical card counts.
                    "Cast" or "DidntCast" => events.OfType<SpellCast>().Count(x => players.Contains(x.Item.Controller) && x.Item.Spell is { } spell
                        && (happened.Span == "ThisGame" && resolvingId >= 0 ? x.Item.Id != resolvingId : spell != ctx.Source || !ExcludesItself())
                        && IsSpell(x, ignoreOther: happened.Span == "ThisGame" && resolvingId >= 0)
                        && (!action.FromHand || events.OfType<CastOptionsChosen>().Any(o => o.Spell == spell && o.Options.Contains("FromHand")))),
                    "Attacked" => events.OfType<AttackersDeclared>().Count(x => players.Contains(x.Player) && x.Attackers.Count > 0),
                    // "If a player attacked you during their last turn": a creature declared attacking you (not a planeswalker of yours).
                    "AttackedYou" => events.OfType<AttackersDeclared>().Count(x => players.Contains(x.Player) && x.Targets is { } at && at.Values.Any(t => t.IsPlayer && t.Player == you)),
                    // "If you didn't play a card from exile this turn": a land put onto the battlefield from there, or a spell cast from there.
                    "Played" when action.What is ObjectSelector { Filter.Zone.Zone: nameof(Zone.Exile) } => events.Select((x, i) => (Event: x, At: i)).Count(p =>
                        (p.Event is LandPlayed played && players.Contains(played.Player) ? (played.Land, Zone.Battlefield)
                            : p.Event is SpellCast { Item: { Spell: { } spell, Controller: var caster } } && players.Contains(caster) ? (spell, Zone.Stack) : ((ObjectId, Zone)?)null) is var (card, to)
                        && events.Take(p.At + 2).OfType<ZoneMoved>().LastOrDefault(m => m.Object == card && m.To == to) is { From: Zone.Exile }),
                    "Played" => events.OfType<LandPlayed>().Count(x => players.Contains(x.Player) && Is(x.Land, Zone.Battlefield)),
                    "SearchedLibrary" => events.OfType<LibrarySearched>().Count(x => players.Contains(x.Player)),
                    // "Each player who tapped a land for mana this turn": a permanent the filter names, tapped for its mana by that player.
                    "TappedForMana" => events.OfType<TappedForMana>().Count(x => players.Contains(x.Player) && Is(x.Object, Zone.Battlefield)),
                    "ActivatedLoyaltyAbility" => events.OfType<AbilityActivated>().Count(x => players.Contains(x.Item.Controller) && x.Item.Source is { } src && state.Object(src) is { } pw && Characteristics.AbilitiesOf(state, pw).ElementAtOrDefault(x.Item.AbilityIndex) is LoyaltyAbility),
                    "Discarded" => events.OfType<Discarded>().Count(x => players.Contains(x.Player) && Is(x.Card, Zone.Graveyard)),
                    "Drew" => events.OfType<Drew>().Count(x => players.Contains(x.Player)),
                    // "If you've cycled a card named {this} four or more times this game": each cycling activation, of a card the filter names.
                    "Cycled" => events.OfType<AbilityActivated>().Count(x => players.Contains(x.Item.Controller) && x.Item.Costs is { } paid && paid.Any(c => c is DiscardThis { Cycling: true })
                        && x.Item.Source is { } cycled && Is(cycled, Zone.Graveyard, ignoreOther: true)),
                    // "If a card left your graveyard this turn", "three or more cards left your graveyard this turn".
                    "CardsLeftGraveyard" => events.OfType<ZoneMoved>().Count(x => x.From == Zone.Graveyard && x.To != Zone.Graveyard && state.Object(x.Object) is { } left && players.Contains(left.Owner) && Is(x.Object, Zone.Graveyard, ignoreOther: true)),
                    "Sacrificed" => events.OfType<Sacrificed>().Count(x => players.Contains(x.Player) && Is(x.Object, Zone.Battlefield)),
                    "GainedLife" => events.OfType<LifeChanged>().Where(x => players.Contains(x.Player) && x.Delta > 0).Sum(x => x.Delta),
                    "LostLife" => events.OfType<LifeChanged>().Where(x => players.Contains(x.Player) && x.Delta < 0).Sum(x => -x.Delta),
                    // "Dealt combat damage by three or more pirates this turn" (Admiral Beckett Brass): different ones, each once.
                    "WasDealtCombatDamage" when action.What is ObjectSelector { Filter: { } dealers } =>
                        events.OfType<DamageDealt>().Where(x => x.Target.IsPlayer && players.Contains(x.Target.Player.Value) && x.Combat && x.Amount > 0 && x.Source is not null)
                            .Select(x => x.Source.Value).Distinct().Count(id => (state.Object(id) is { Zone: Zone.Battlefield } here ? here : state.LastKnownOf(id)) is { } dealer
                                && Filters.Matches(state, dealers with { Zone = null }, dealer with { Zone = Zone.Battlefield }, ctx.Controller, ctx.Source)),
                    "WasDealtDamage" or "WasDealtNoncombatDamage" or "WasDealtCombatDamage" => events.OfType<DamageDealt>().Count(x =>
                        x.Target.IsPlayer && players.Contains(x.Target.Player.Value) && (action.Action == "WasDealtDamage" || x.Combat == (action.Action == "WasDealtCombatDamage"))
                        // "Target player dealt damage by this creature this turn": by that source.
                        && (action.What is not Self || x.Source == ctx.Source)),
                    // "If you attacked with creatures with total power 6 or greater this combat": the attackers' power added up,
                    // not asked of each of them.
                    "AttackedWith" when action.What is ObjectSelector { Filter: { With: { } with } pack } && with.OfType<CharacteristicBound>().FirstOrDefault(b => b.Total) is { } bound =>
                        Quantities.Evaluate(bound.Value, ctx) is { } packBound
                        && Filters.Compare(events.OfType<AttackersDeclared>().Where(x => players.Contains(x.Player)).SelectMany(x => x.Attackers).Distinct()
                            .Select(id => state.Object(id) is { Zone: Zone.Battlefield } there ? there : state.LastKnownOf(id))
                            .Where(x => x is not null && Filters.Matches(state, pack with { Zone = null, With = with.Where(p => p != bound).ToList() }, x with { Zone = Zone.Battlefield }, you, ctx.Source, ctx: ctx))
                            .Sum(x => bound.Characteristics.Sum(c => c switch
                            {
                                "Power" => Characteristics.Of(state, x).Power,
                                "Toughness" => Characteristics.Of(state, x).Toughness,
                                _ => 0,
                            })), bound.Comparison, packBound) ? 1 : 0,
                    // (A creature that attacked in two combats is one creature still: ruling on Windbrisk Heights.)
                    "AttackedWith" => events.OfType<AttackersDeclared>().Where(x => players.Contains(x.Player)).SelectMany(x => x.Attackers).Distinct().Count(id => Is(id, Zone.Battlefield)),
                    _ => 0,
                };
                // "If you attacked with two or more creatures this turn" (Wedding Announcement): the bound is on what was attacked with.
                var threshold = action.Count ?? (action.Action == "AttackedWith" && action.What is ObjectSelector { Quantifier: Quantifier.Count, Count: Bound attackers } ? attackers : null);
                var holds = threshold is { } wanted ? Holds(count, wanted, ctx) : count > 0;
                if (ctx.Game is { } counting)
                    counting.LastHappenedCount = count;
                return action.Action == "DidntCast" ? !holds : holds;
            }

            case PlayerEvent playerEvent:
            {
                ImmutableList<PlayerId> players;
                // "One of their opponents": the opponents of whoever the effect is about.
                if (playerEvent.Player is Reference { Text: { } text } && text.Contains("opponent"))
                {
                    var about = ctx.TriggerSubject is { IsPlayer: true } subject ? subject.Player.Value : ctx.Controller;
                    players = state.OpponentsOf(about).ToImmutableList();
                }
                else
                    players = Resolver.Players(playerEvent.Player, ctx);
                return playerEvent.Event switch
                {
                    "IsDealtDamage" => events.OfType<DamageDealt>().Any(x => x.Target.IsPlayer && players.Contains(x.Target.Player.Value)),
                    "LosesLife" or "LostLife" => events.OfType<LifeChanged>().Any(x => x.Delta < 0 && players.Contains(x.Player)),
                    "GainsLife" or "GainedLife" => events.OfType<LifeChanged>().Any(x => x.Delta > 0 && players.Contains(x.Player)),
                    // "If you've waterbended, earthbended, firebended and airbended this turn" (one of each asked).
                    "Waterbends" or "Earthbends" or "Firebends" or "Airbends" => events.OfType<KeywordActionTaken>().Any(x => x.Keyword == playerEvent.Event[..^1] && players.Contains(x.Player)),
                    _ => null,
                };
            }

            case ObjectEvent objectEvent:
            {
                // Who it's about: the object a filter is testing ("target creature that was dealt damage this turn"), the source, or a selector's matches.
                // "If equipped creature didn't deal combat damage to a creature this turn": the one this is attached to, not any equipped creature.
                var named = objectEvent.Subject is null or Self or ObjectSelector { Quantifier: not Quantifier.Attached } ? null : Subjects(objectEvent.Subject, ctx);
                Func<ObjectId, Zone, bool> about = objectEvent.Subject switch
                {
                    null => (id, _) => ctx.Subject is { IsObject: true } subject ? subject.Object == id : id == ctx.Source,
                    Self => (id, _) => id == ctx.Source,
                    ObjectSelector { Quantifier: not Quantifier.Attached } selector => (id, zone) => (zone == Zone.Battlefield ? AsItWas(state, id) : state.Object(id)) is { } obj && Filters.Matches(state, selector.Filter with { Zone = null }, obj with { Zone = zone }, you, ctx.Source, selector.Other ? ctx.Source : null, ctx: ctx),
                    _ => (id, _) => named.Contains(id),
                };
                // "Creatures that blocked or were blocked by it this turn": the other side of the block.
                // (This creature's own blocks, though it has died since: Defiant Vanguard.)
                var others = objectEvent.Other is null ? null : objectEvent.Other is Self && ctx.Source is { } itself ? [itself] : Resolver.Objects(objectEvent.Other, ctx);
                // "By a Zombie this turn" (Time to Reflect): by one that was a Zombie at the moment of the block, whatever it is now and wherever (rulings).
                bool Opposite(ObjectId id, BlockersDeclared blocks) => others is null
                    || (objectEvent.Other is ObjectSelector { Filter: { } kind, Quantifier: Quantifier.Any } && state.AsBlocked?.Find(x => ReferenceEquals(x.Blocks, blocks)).Then is { } then
                        ? then.Object(id) is { } met && Filters.Matches(then, kind with { Zone = null }, met, you, ctx.Source) : others.Contains(id));
                // "If a creature card was put into your graveyard from anywhere this turn": the zone is the subject's, and its owner's where one is named.
                var into = objectEvent.Subject is ObjectSelector { Filter.Zone: { } arrival } && Enum.TryParse<Zone>(arrival.Zone, out var zoneInto) ? zoneInto : (Zone?)null;
                var intoOwners = objectEvent.Subject is ObjectSelector { Filter.Zone.Owner: { } zoneOwner } ? Resolver.Players(zoneOwner, ctx) : null;
                bool PutInto(ZoneMoved moved, bool fromBattlefield) =>
                    moved.To == into && (!fromBattlefield || moved.From == Zone.Battlefield) && about(moved.Object, moved.From == Zone.Battlefield && fromBattlefield ? Zone.Battlefield : moved.To)
                    && (intoOwners is null || (state.Object(moved.Object) ?? state.LastKnownOf(moved.Object)) is { } put && intoOwners.Contains(put.Owner));
                // "If equipped creature didn't deal combat damage this turn" with nothing equipped: there is no such creature, so not.
                var nobody = named is not null && !named.Any();
                var count = objectEvent.Events.Sum(name => name switch
                {
                    "DidntDealCombatDamageToACreature" or "WasntDealtDamage" or "DidntEnter" when nobody => 0,
                    "PutIntoZone" => events.OfType<ZoneMoved>().Count(x => PutInto(x, false)),
                    "PutIntoZoneFromTheBattlefield" => events.OfType<ZoneMoved>().Count(x => PutInto(x, true)),
                    "WasBlockedBy" => events.OfType<BlockersDeclared>().Sum(x => x.Blocks.Count(b => about(b.Attacker, Zone.Battlefield) && Opposite(b.Blocker, x))),
                    "BlockedOrWasBlockedBy" => events.OfType<BlockersDeclared>().Sum(x => x.Blocks.Count(b => about(b.Attacker, Zone.Battlefield) && Opposite(b.Blocker, x)
                        || about(b.Blocker, Zone.Battlefield) && Opposite(b.Attacker, x))),
                    // "If this creature was cast this turn", "if you haven't cast the card".
                    // (One that has left the battlefield since and come back wasn't cast: Rock Jockey.)
                    "Cast" => events.OfType<SpellCast>().Count(x => x.Item.Spell is { } spell && about(spell, Zone.Stack)
                        && (objectEvent.Subject is not Self || state.Object(spell) is not { Zone: Zone.Battlefield } there || there.WasCastWith("Cast"))),
                    // "If a creature spell you cast this turn was countered by a spell or ability an opponent controlled": the spell
                    // as it was cast, whose caster is the one "under the control of", and who countered it the one "by".
                    "Countered" => events.OfType<Countered>().Count(x => events.OfType<SpellCast>().FirstOrDefault(c => c.Item.Id == x.StackId) is { Item: { Spell: { } spell } cast }
                        && about(spell, Zone.Stack)
                        && (objectEvent.UnderControlOf is null || Resolver.Players(objectEvent.UnderControlOf, ctx).Contains(cast.Controller))
                        && (objectEvent.ByController is not { } by || x.By is { } counterer && Resolver.Players(by.Player, ctx).Contains(counterer) != by.Negated)),
                    // "If a noncreature permanent under your control was destroyed this turn by a spell or ability an opponent controlled."
                    "Destroyed" => events.OfType<Destroyed>().Count(x => about(x.Object, Zone.Battlefield)
                        && (objectEvent.ByController is not { } destroyer || x.By is { } by && Resolver.Players(destroyer.Player, ctx).Contains(by) != destroyer.Negated)),
                    "Sacrificed" => events.OfType<Sacrificed>().Count(x => about(x.Object, Zone.Battlefield)),
                    "DidntDealCombatDamageToACreature" => events.OfType<DamageDealt>().Any(x => x.Combat && x.Target.IsObject && x.Source is { } dealer && about(dealer, Zone.Battlefield)) ? 0 : 1,
                    "WasntDealtDamage" => events.OfType<DamageDealt>().Any(x => x.Target.IsObject && about(x.Target.Object.Value, Zone.Battlefield)) ? 0 : 1,
                    "DidntEnter" => events.OfType<ZoneMoved>().Any(x => x.To == Zone.Battlefield && about(x.Object, Zone.Battlefield)) ? 0 : 1,
                    "EnteredFromYourGraveyard" or "EntersFromYourGraveyard" => events.OfType<ZoneMoved>().Count(x => x is { From: Zone.Graveyard, To: Zone.Battlefield } && about(x.Object, Zone.Battlefield) && state.Object(x.Object)?.Owner == you),
                    // "If that creature entered from a graveyard" (Breathless Knight): any player's graveyard.
                    "EntersFromAGraveyard" => events.OfType<ZoneMoved>().Count(x => x is { From: Zone.Graveyard, To: Zone.Battlefield } && about(x.Object, Zone.Battlefield)),
                    "EntersFromExile" => events.OfType<ZoneMoved>().Count(x => x is { From: Zone.Exile, To: Zone.Battlefield } && about(x.Object, Zone.Battlefield)),
                    // "If it entered from your library."
                    "EntersFromYourLibrary" => events.OfType<ZoneMoved>().Count(x => x is { From: Zone.Library, To: Zone.Battlefield } && about(x.Object, Zone.Battlefield) && state.Object(x.Object)?.Owner == you),
                    "DealsCombatDamageToAnOpponent" => events.OfType<DamageDealt>().Count(x => x.Combat && x.Source is { } dealer && x.Target.IsPlayer && x.Target.Player != you && about(dealer, Zone.Battlefield)),
                    "DealtCombatDamageToAPlayer" => events.OfType<DamageDealt>().Count(x => x.Combat && x.Source is { } dealer && x.Target.IsPlayer && about(dealer, Zone.Battlefield)),
                    "DealtCombatDamage" => events.OfType<DamageDealt>().Count(x => x is { Combat: true, Amount: > 0, Source: { } dealer } && about(dealer, Zone.Battlefield)),
                    "IsPutIntoExile" => events.OfType<ZoneMoved>().Count(x => x.To == Zone.Exile && about(x.Object, Zone.Exile)),
                    // "If this creature hasn't been exerted this turn".
                    "Exerted" => events.OfType<KeywordActionTaken>().Count(x => x is { Keyword: "Exert", Object: { } exerted } && about(exerted, Zone.Battlefield)),
                    "Died" => events.OfType<ZoneMoved>().Count(x => x is { From: Zone.Battlefield, To: Zone.Graveyard }
                        // ("If a land you controlled was put into a graveyard from the battlefield": what it names, creature or not.)
                        && (DiedACreature(state, x.Object) || objectEvent.Subject is ObjectSelector { Filter.Kinds: [{ Value: "Land" or "Artifact" or "Enchantment" or "Permanent" }] }) && about(x.Object, Zone.Battlefield)
                        && (objectEvent.UnderControlOf is null || Resolver.Players(objectEvent.UnderControlOf, ctx).Contains(x.LeftController ?? AsItWas(state, x.Object).Owner))),
                    // "If a face-down creature entered the battlefield under your control this turn" (Tunnel Tipster): face down as it
                    // entered, whatever it has been turned since.
                    "Entered" or "EntersTheBattlefield" when objectEvent.Subject is ObjectSelector { Filter: { Qualifiers: { } faces } hidden } && faces.Any(IsFaceDown) =>
                        events.OfType<ZoneMoved>().Count(x => x is { To: Zone.Battlefield, FaceDown: true } && AsItWas(state, x.Object) is { } was
                            && Filters.Matches(state, hidden with { Zone = null, Qualifiers = [.. faces.Where(q => !IsFaceDown(q))] }, was with { Zone = Zone.Battlefield, FaceDown = true }, you, ctx.Source)
                            && (objectEvent.UnderControlOf is null || Resolver.Players(objectEvent.UnderControlOf, ctx).Contains(x.Controller))),
                    "Entered" or "EntersTheBattlefield" => events.OfType<ZoneMoved>().Count(x => x.To == Zone.Battlefield && about(x.Object, Zone.Battlefield)
                        // "Whenever a land enters, if that player had another land enter this turn" (Tunnel Ignus): another than the one that just did.
                        && !(objectEvent.Subject is ObjectSelector { Other: true } && ctx.TriggerSubject?.Object == x.Object)
                        && (objectEvent.UnderControlOf is null || Resolver.Players(objectEvent.UnderControlOf, ctx).Contains(x.Controller))),
                    "EnteredUnderYourControl" => events.OfType<ZoneMoved>().Count(x => x.To == Zone.Battlefield && x.Controller == you && about(x.Object, Zone.Battlefield)),
                    // "Unless it came under your control this turn": entered so, or taken from another.
                    "CameUnderYourControl" => events.Count(x => x is ZoneMoved { To: Zone.Battlefield } came && came.Controller == you && about(came.Object, Zone.Battlefield)
                        || x is ControlChanged gained && gained.Controller == you && about(gained.Object, Zone.Battlefield)),
                    // "Cards in your graveyard that were put there (from the battlefield) this turn": arrived in the zone they're in now.
                    "PutThere" => events.OfType<ZoneMoved>().Count(x => state.Object(x.Object) is { } arrived && x.To == arrived.Zone && about(x.Object, arrived.Zone)),
                    // (By its last move: a card that died and has since left the graveyard and come back wasn't put there from the battlefield.)
                    "PutThereFromTheBattlefield" => events.OfType<ZoneMoved>().Count(x => x.From == Zone.Battlefield && ReferenceEquals(x, events.OfType<ZoneMoved>().Last(y => y.Object == x.Object)) && state.Object(x.Object) is { } arrived && x.To == arrived.Zone && about(x.Object, arrived.Zone)),
                    // "… that were put there from anywhere other than the battlefield this turn".
                    "PutThereFromElsewhere" => events.OfType<ZoneMoved>().Count(x => x.From != Zone.Battlefield && state.Object(x.Object) is { } arrived && x.To == arrived.Zone && about(x.Object, arrived.Zone)),
                    // "Cards in your graveyard that were put there from your library this turn".
                    "PutThereFromTheLibrary" => events.OfType<ZoneMoved>().Count(x => x.From == Zone.Library && state.Object(x.Object) is { } arrived && x.To == arrived.Zone && about(x.Object, arrived.Zone)),
                    // "Target land card in a graveyard that was milled this turn": milled, and in the graveyard it was milled into since.
                    "Milled" => events.Select((x, i) => (x, i)).Count(m => m.x is Milled milled && state.Object(milled.Card) is { Zone: Zone.Graveyard } && about(milled.Card, Zone.Graveyard)
                        && !events.Skip(m.i + 1).OfType<ZoneMoved>().Any(x => x.Object == milled.Card && x.From == Zone.Graveyard)),
                    "WasTurnedFaceUp" => events.OfType<TurnedFace>().Count(x => !x.FaceDown && about(x.Object, Zone.Battlefield)),
                    "Attacked" => events.OfType<AttackersDeclared>().Sum(x => x.Attackers.Count(id => about(id, Zone.Battlefield))),
                    // "As long as it attacked a battle this turn": declared attacking one.
                    "AttackedABattle" => events.OfType<AttackersDeclared>().Sum(x => x.Attackers.Count(id => about(id, Zone.Battlefield)
                        && x.Targets?.GetValueOrDefault(id).Object is { } attacked && state.Object(attacked)?.Card.Types.Contains("Battle") == true)),
                    // "Target creature that attacked you this turn": declared attacking the player, not a planeswalker.
                    "AttackedYou" => events.OfType<AttackersDeclared>().Sum(x => x.Attackers.Count(id => about(id, Zone.Battlefield) && x.Targets?.GetValueOrDefault(id) is { IsPlayer: true } at && at.Player == you)),
                    // "Unless a creature with greater power also attacks", "if a creature you control attacks": another creature among the attackers declared.
                    "Attacks" => events.OfType<AttackersDeclared>().Sum(x => x.Attackers.Count(id => about(id, Zone.Battlefield) && (objectEvent.Subject is not ObjectSelector || id != ctx.Source))),
                    "Blocks" => events.OfType<BlockersDeclared>().Sum(x => x.Blocks.Select(b => b.Blocker).Distinct().Count(id => about(id, Zone.Battlefield) && (objectEvent.Subject is not ObjectSelector || id != ctx.Source))),
                    // "Creatures that blocked this creature this turn" (Joven's Ferrets): that one, not any attacker.
                    "Blocked" => events.OfType<BlockersDeclared>().Sum(x => x.Blocks.Where(b => others is null || others.Contains(b.Attacker)).Select(b => b.Blocker).Distinct().Count(id => about(id, Zone.Battlefield))),
                    "AttackedOrBlocked" => events.OfType<AttackersDeclared>().Sum(x => x.Attackers.Count(id => about(id, Zone.Battlefield))) + events.OfType<BlockersDeclared>().Sum(x => x.Blocks.Select(b => b.Blocker).Distinct().Count(id => about(id, Zone.Battlefield))),
                    "DidntAttack" => events.OfType<AttackersDeclared>().Any(x => x.Attackers.Any(id => about(id, Zone.Battlefield))) ? 0 : 1,
                    // "Each creature you control that didn't attack or enter this turn": neither.
                    "DidntAttackOrEnter" => events.OfType<AttackersDeclared>().Any(x => x.Attackers.Any(id => about(id, Zone.Battlefield)))
                        || events.OfType<ZoneMoved>().Any(x => x.To == Zone.Battlefield && about(x.Object, Zone.Battlefield)) ? 0 : 1,
                    // "Any target that was dealt damage this turn" (Needle Drop): a player subject checks damage dealt to that player.
                    "WasDealtDamage" => objectEvent.Subject is null && ctx.Subject is { IsPlayer: true, Player: { } damagedPlayer }
                        ? events.OfType<DamageDealt>().Count(x => x.Target.IsPlayer && x.Target.Player == damagedPlayer)
                        : events.OfType<DamageDealt>().Count(x => x.Target.IsObject && about(x.Target.Object.Value, Zone.Battlefield)),
                    // "If a creature or planeswalker an opponent controlled was dealt excess damage this turn" (rule 120.4a): as it
                    // was then, where it has since left the battlefield.
                    "WasDealtExcessDamage" => events.OfType<DamageDealt>().Count(x => x.Excess > 0 && x.Target.IsObject
                        && (objectEvent.Subject is ObjectSelector { Quantifier: not Quantifier.Attached } then
                            && (state.Object(x.Target.Object.Value) is { Zone: Zone.Battlefield } still ? still : state.LastKnownOf(x.Target.Object.Value) ?? state.Object(x.Target.Object.Value)) is { } was
                                ? Filters.Matches(state, then.Filter with { Zone = null }, was with { Zone = Zone.Battlefield }, you, ctx.Source, then.Other ? ctx.Source : null, ctx: ctx)
                                : about(x.Target.Object.Value, Zone.Battlefield))),
                    // "If it was dealt noncombat damage this turn."
                    "WasDealtNoncombatDamage" => objectEvent.Subject is null && ctx.Subject is { IsPlayer: true, Player: { } noncombatPlayer }
                        ? events.OfType<DamageDealt>().Count(x => !x.Combat && x.Target.IsPlayer && x.Target.Player == noncombatPlayer)
                        : events.OfType<DamageDealt>().Count(x => !x.Combat && x.Target.IsObject && about(x.Target.Object.Value, Zone.Battlefield)),
                    // "Each creature that dealt damage to it this turn": to one of the others, where they're named.
                    // "If a giant, wizard, or spell you controlled dealt damage to it this turn": an instant or sorcery dealt it as a spell.
                    "DealtDamage" => events.OfType<DamageDealt>().Count(x => x.Source is { } dealer && about(dealer, state.Object(dealer)?.Card.IsPermanentCard == false ? Zone.Stack : Zone.Battlefield)
                        && (others is null || x.Target.Object is { } dealtTo && others.Contains(dealtTo))),
                    // "Three or more sources you controlled dealt damage this turn": each source once.
                    "SourceDealtDamage" => events.OfType<DamageDealt>().Where(x => x.Source is { } dealer && about(dealer, Zone.Battlefield)).Select(x => x.Source).Distinct().Count(),
                    "DealtCombatDamageToYou" => events.OfType<DamageDealt>().Count(x => x.Combat && x.Source is { } struck && x.Target.Player == you && about(struck, Zone.Battlefield)),
                    "DealtDamageToYou" => events.OfType<DamageDealt>().Count(x => x.Source is { } dealer && x.Target.Player == you && about(dealer, Zone.Battlefield)),
                    // "If you've been dealt damage by two or more creatures this turn": each source once, however often it dealt damage.
                    "SourceDealtDamageToYou" => events.OfType<DamageDealt>().Where(x => x.Source is { } dealer && x.Target.IsPlayer && x.Target.Player == you && about(dealer, Zone.Battlefield)).Select(x => x.Source).Distinct().Count(),
                    // "If this creature regenerated this turn".
                    "Regenerated" => events.OfType<Regenerated>().Count(x => about(x.Object, Zone.Battlefield)),
                    "DealtDamageToAnOpponent" => events.OfType<DamageDealt>().Count(x => x.Source is { } dealer && x.Target.IsPlayer && x.Target.Player != you && about(dealer, Zone.Battlefield)),
                    // "If Wolverine dealt damage to another creature this turn": one that has died since was a creature as it was dealt it.
                    "DealtDamageToAnotherCreature" => events.OfType<DamageDealt>().Count(x => x.Source is { } dealer && x.Target.IsObject && x.Target.Object != dealer
                        && (state.Object(x.Target.Object.Value) is { Zone: Zone.Battlefield } there ? there : state.LastKnownOf(x.Target.Object.Value)) is { } dealt
                        && Characteristics.Of(state, dealt with { Zone = Zone.Battlefield }).IsCreature && about(dealer, Zone.Battlefield)),
                    // "If a nonland permanent left the battlefield this turn".
                    "LeftTheBattlefield" => events.OfType<ZoneMoved>().Count(x => x.From == Zone.Battlefield && about(x.Object, Zone.Battlefield)
                        && (objectEvent.UnderControlOf is null || Resolver.Players(objectEvent.UnderControlOf, ctx).Contains(x.LeftController ?? AsItWas(state, x.Object).Owner))),
                    // "If a +1/+1 counter was put on a permanent under your control this turn".
                    "CountersPut" => events.OfType<CountersChanged>().Count(x => x.Delta > 0 && (objectEvent.Counters?.Kind is not { } kind || kind == x.Kind) && about(x.Object, Zone.Battlefield)
                        // "If you put a counter on a creature this turn": who put it.
                        && (objectEvent.Actor is null || x.By is { } putter && Resolver.Players(objectEvent.Actor, ctx).Contains(putter))
                        && (objectEvent.UnderControlOf is null || Resolver.Players(objectEvent.UnderControlOf, ctx).Contains(state.Object(x.Object)?.Controller ?? you))),
                    // Blocked by creatures declared as blockers, or made blocked by an effect.
                    "WasBlocked" => events.OfType<BlockersDeclared>().Sum(x => x.Blocks.Select(b => b.Attacker).Distinct().Count(id => about(id, Zone.Battlefield)))
                        + events.OfType<BecameBlocked>().Count(x => about(x.Attacker, Zone.Battlefield)),
                    // "Except for creatures that couldn't attack": among those that could have been declared as attackers.
                    "CouldAttack" => events.OfType<AttackersAvailable>().Sum(x => x.Creatures.Count(id => about(id, Zone.Battlefield))),
                    "Discarded" => events.OfType<Discarded>().Count(x => about(x.Card, Zone.Graveyard)),
                    // "Each creature that crewed it this turn": the vehicle is the source.
                    "CrewsAVehicle" => events.OfType<Crewed>().Count(x => !x.Saddle && x.Vehicle == ctx.Source && about(x.Creature, Zone.Battlefield)),
                    // "Target creature that saddled it this turn": the mount is the source.
                    "SaddlesAMount" => events.OfType<Crewed>().Count(x => x.Saddle && x.Vehicle == ctx.Source && about(x.Creature, Zone.Battlefield)),
                    _ => 0,
                });
                if (ctx.Game is { } counted)
                    counted.LastHappenedCount = count;
                return objectEvent.Subject is ObjectSelector { Count: { } wanted } ? Holds(count, wanted, ctx) : count > 0;
            }

            default:
                return null;
        }
    }

    /// <summary>The battlefield as this turn began (empty where the turn's beginning wasn't seen).</summary>
    public static ImmutableList<PermanentAtTurnStart> AtTurnStart(GameState state) =>
        state.ThisTurnEventList.OfType<TurnBeganWith>().FirstOrDefault()?.Permanents ?? [];

    /// <summary>
    /// "A creature of their choice that they controlled since the beginning of the turn": on the battlefield as the turn
    /// began, under the same controller, and neither left the battlefield nor changed control since.
    /// </summary>
    public static bool ControlledSinceTurnBegan(GameState state, GameObject obj) =>
        obj.Zone == Zone.Battlefield
        && AtTurnStart(state).Any(x => x.Object == obj.Id && x.Controller == obj.Controller && x.ZoneChangeCount == obj.ZoneChangeCount)
        && !state.ThisTurnEventList.OfType<ControlChanged>().Any(x => x.Object == obj.Id);

    /// <summary>
    /// "Since your last upkeep": what the game kept after that player's last upkeep began. During that player's upkeep (as
    /// "at the beginning of your upkeep, … if it has blocked … since your last upkeep" is read), the last one is the one before
    /// this; with none before, the whole game.
    /// </summary>
    static ImmutableList<GameEvent> SinceLastUpkeep(GameState state, PlayerId player)
    {
        var all = state.GameEventList;
        var skip = state is { Step: Step.Upkeep } && state.ActivePlayer == player ? 1 : 0;
        for (var i = all.Count - 1; i >= 0; i--)
            if (all[i] is StepBegan { Step: Step.Upkeep } upkeep && upkeep.Player == player && skip-- == 0)
                return all.GetRange(i + 1, all.Count - i - 1);
        return all;
    }

    static ImmutableList<GameEvent> SinceLastTurnEnded(GameState state, PlayerId player)
    {
        var all = state.GameEventList;
        var seenOwnTurn = false;
        var cut = -1;
        for (var i = all.Count - 1; i >= 0; i--)
        {
            if (all[i] is TurnBegan turn)
            {
                if (turn.Player == player)
                {
                    if (state.ActivePlayer == player && !seenOwnTurn)
                    {
                        seenOwnTurn = true;
                        cut = i;
                        continue;
                    }
                    return cut >= 0 ? all.GetRange(cut, all.Count - cut) : ImmutableList<GameEvent>.Empty;
                }
                cut = i;
            }
        }
        return all;
    }

    /// <summary>
    /// "Previously", said of what a permanent did: what the game kept since it last changed zones (a permanent that leaves
    /// and returns is a new object, without the old one's past); the whole game for one without a source.
    /// </summary>
    static ImmutableList<GameEvent> SinceItBecame(GameState state, ObjectId? source)
    {
        var all = state.GameEventList;
        if (source is not { } it)
            return all;
        for (var i = all.Count - 1; i >= 0; i--)
            if (all[i] is ZoneMoved moved && moved.Object == it)
                return all.GetRange(i + 1, all.Count - i - 1);
        return all;
    }

    /// <summary>The damage dealt since the spell or ability now resolving began to.</summary>
    static IEnumerable<DamageDealt> DamageThisResolution(Game game)
    {
        for (var i = game.Log.Count - 1; i >= 0 && game.Log[i] is not ResolutionBegan; i--)
            if (game.Log[i] is DamageDealt dealt)
                yield return dealt;
    }

    /// <summary>The objects a reference names: what it resolves to, or, for an aura's or equipment's "it" naming nothing, what the source is attached to.</summary>
    static ImmutableList<ObjectId> Subjects(Selector subject, EffectContext ctx)
    {
        var objects = subject is null or Self ? (ctx.Source is { } self ? [self] : []) : Resolver.Objects(subject, ctx);
        if (objects.Count == 0 && subject is Reference && ctx.Source is { } holder && ctx.State.Object(holder)?.AttachedTo is { } host)
            objects = [host];
        return objects;
    }

    static bool Holds(int count, Quantity wanted, EffectContext ctx) =>
        wanted switch
        {
            Bound bound when Quantities.Evaluate(bound.Value, ctx) is { } threshold => Filters.Compare(count, bound.Comparison, threshold),
            Fixed { Value: 0 } => count == 0,
            Fixed exactly => count >= exactly.Value,
            _ => count > 0,
        };
}
