using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-two: override batch 167 — suspend (702.62). Its upkeep and last-counter abilities
/// are triggered abilities of the exiled card, so the cast follows whatever removes the last time counter and players
/// may respond; a suspended card (in exile, with suspend and a time counter) can be the target of "target permanent or
/// suspended card", and a card given suspend in exile is suspended; Jhoira's Timebug, Taigam, Master Opportunist.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Takes the targets it prefers first (then the other player's, then its own), answers yes (or no), picks the option
    /// naming <see cref="Mode"/>, the largest number; passes priority. Remembers what it was asked.
    /// </summary>
    sealed class Agent(bool yes = true) : IDecisionMaker
    {
        public bool Yes { get; set; } = yes;
        public string Mode { get; set; }
        public HashSet<TargetRef> Prefer { get; } = [];
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => Prefer.Contains(x) ? -1 : x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(Math.Max(targets.Min, 1))),
                YesNo => new DecisionResponse(Yes: Yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(Mode is { } mode && one.Options.FindIndex(x => x.Contains(mode, StringComparison.OrdinalIgnoreCase)) is >= 0 and var at ? at : 0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }

        public int CastPrompts => Asked.OfType<YesNo>().Count(x => x.Prompt.Contains("without paying its mana cost"));
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A card in exile with that many time counters on it.</summary>
    static ObjectId Exiled(Game game, string name, int timeCounters, int player = 0)
    {
        var id = Put(game, Cards.Named(name), player, Zone.Exile);
        if (timeCounters > 0)
            game.Emit(new CountersChanged(id, "time", timeCounters));
        return id;
    }

    static (Game Game, Agent Me, Agent Them) Started(bool yes = true)
    {
        var me = new Agent(yes);
        var them = new Agent(false);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, them, 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.CheckStateAndTriggers();
        return (game, me, them);
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId Cast(Game game, string name, int player = 0)
    {
        var spell = Put(game, Cards.Named(name), player, Zone.Hand);
        Flush(game, player);
        game.Take(game.LegalActions(new PlayerId(player)).OfType<CastSpell>().First(x => x.Card == spell && x.Alternative == -1), new PlayerId(player));
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
    }

    static int Time(Game game, ObjectId id) => game.State.Object(id).CountersOf("time");

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    // ---- The last time counter, removed by an effect -------------------------------------------------------------

    [Fact]
    public void RemovingTheLastTimeCounterByAnEffectTriggersTheCastWhichHappensAsTheTriggerResolves()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 2);
        me.Mode = "RemoveCounters";
        me.Prefer.Add(TargetRef.Of(bolt));
        me.Prefer.Add(TargetRef.Of(P1));

        // Fury Charm at instant speed, in the main phase: "remove two time counters from target permanent or suspended card".
        Cast(game, "Fury Charm");
        game.ResolveStack(1);
        game.CheckStateAndTriggers();

        // The last counter is off, the card still in exile: the cast is a trigger on the stack, not done yet.
        Assert.Equal(0, Time(game, bolt));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal("Rift Bolt trigger", Assert.Single(game.State.Stack).Description);
        Assert.Equal(0, me.CastPrompts);

        Settle(game);

        Assert.Equal(1, me.CastPrompts);
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void TheCastIsOptionalAndACardNotCastStaysExiled()
    {
        var (game, me, _) = Started(yes: false);
        var bolt = Exiled(game, "Rift Bolt", 1);
        me.Mode = "RemoveCounters";
        me.Prefer.Add(TargetRef.Of(bolt));

        Cast(game, "Fury Charm");
        Settle(game);

        Assert.Equal(1, me.CastPrompts);
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(20, game.P1().Life);
        // No time counter on it: no longer suspended, and nothing more happens at the next upkeep.
        Assert.False(Game.IsSuspended(game.State, game.State.Object(bolt)));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(1, me.CastPrompts);
    }

    [Fact]
    public void ACreatureCastAsItsLastTimeCounterIsRemovedHasHaste()
    {
        var (game, me, _) = Started();
        var ephemeron = Exiled(game, "Errant Ephemeron", 1);
        me.Mode = "RemoveCounters";
        me.Prefer.Add(TargetRef.Of(ephemeron));

        Cast(game, "Fury Charm");
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, ephemeron));
        Assert.True(Characteristics.Of(game.State, game.State.Object(ephemeron)).HasKeyword("Haste"));

        // One cast from the hand has none.
        var other = Put(game, Cards.Named("Errant Ephemeron"), 0, Zone.Hand);
        Flush(game);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == other && x.Alternative == -1), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, other));
        Assert.False(Characteristics.Of(game.State, game.State.Object(other)).HasKeyword("Haste"));
    }

    [Fact]
    public void TheUpkeepTriggerCanBeRespondedTo()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 1);
        var timebug = Put(game, Cards.Named("Jhoira's Timebug"), 0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();

        // The upkeep's "remove a time counter from it" waits on the stack.
        Assert.Equal("Rift Bolt trigger", Assert.Single(game.State.Stack).Description);
        Assert.Equal(1, Time(game, bolt));

        // In response, Jhoira's Timebug puts another time counter on it.
        me.Mode = "PutCounters";
        me.Prefer.Add(TargetRef.Of(bolt));
        Activate(game, timebug);
        game.ResolveStack(1);
        Assert.Equal(2, Time(game, bolt));

        Settle(game);

        Assert.Equal(1, Time(game, bolt));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(0, me.CastPrompts);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void RiftBoltIsCastAtItsOwnersUpkeepNotTheOpponents()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 1);
        me.Prefer.Add(TargetRef.Of(P1));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(1, Time(game, bolt));

        game.PlayTurn(P0);
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void ParadoxHazeTakesTwoTimeCountersOffInOneTurn()
    {
        var (game, me, _) = Started(yes: false);
        var bloom = Exiled(game, "Lotus Bloom", 3);
        var haze = Put(game, Cards.Named("Paradox Haze"), 0, Zone.Hand);
        game.MoveToZone(haze, Zone.Battlefield, P0, attachToPlayer: P0);

        game.PlayTurn(P0);

        Assert.Equal(1, Time(game, bloom));
        Assert.Equal(Zone.Exile, Where(game, bloom));
    }

    [Fact]
    public void LotusBloomIsCastAtTheUpkeepItsLastCounterComesOff()
    {
        var (game, _, _) = Started();
        var bloom = Exiled(game, "Lotus Bloom", 1);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Battlefield, Where(game, bloom));
    }

    // ---- Targeting and counting suspended cards ------------------------------------------------------------------

    [Fact]
    public void TargetPermanentOrSuspendedCardOffersSuspendedCardsOnly()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 2);
        var bare = Exiled(game, "Rift Bolt", 0);
        var bears = Exiled(game, "Grizzly Bears", 2);
        var watcher = Put(game, Cards.Named("Aven Riftwatcher"), 0);
        Settle(game);
        me.Mode = "RemoveCounters";
        me.Prefer.Add(TargetRef.Of(bolt));

        Cast(game, "Fury Charm");

        var offered = me.Asked.OfType<ChooseTargets>().Last().Candidates;
        Assert.Contains(TargetRef.Of(bolt), offered);
        Assert.Contains(TargetRef.Of(watcher), offered);
        // An exiled card with suspend and no time counter isn't suspended, nor is one with time counters and no suspend.
        Assert.DoesNotContain(TargetRef.Of(bare), offered);
        Assert.DoesNotContain(TargetRef.Of(bears), offered);

        game.ResolveStack(1);
        Assert.Equal(0, Time(game, bolt));
        Assert.Equal(2, Time(game, bears));
    }

    [Fact]
    public void ShivanSandMagePutsTwoTimeCountersOnASuspendedCard()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 1);
        me.Mode = "PutCounters";
        me.Prefer.Add(TargetRef.Of(bolt));

        Put(game, Cards.Named("Shivan Sand-Mage"), 0);
        Settle(game);

        Assert.Equal(3, Time(game, bolt));
    }

    [Fact]
    public void VensersDiffusionReturnsASuspendedCardToItsOwnersHand()
    {
        var (game, me, _) = Started();
        var theirs = Exiled(game, "Rift Bolt", 2, player: 1);
        me.Prefer.Add(TargetRef.Of(theirs));

        Cast(game, "Venser's Diffusion");
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, theirs));
        Assert.Contains(theirs, game.P1().Hand);
    }

    [Fact]
    public void DustOfMomentsTakesCountersOffSuspendedCardsButNotOtherExiledCards()
    {
        var (game, me, _) = Started(yes: false);
        var bolt = Exiled(game, "Rift Bolt", 3);
        var bears = Exiled(game, "Grizzly Bears", 3);
        var watcher = Put(game, Cards.Named("Aven Riftwatcher"), 0);
        Settle(game);
        me.Mode = "RemoveCounters";

        Cast(game, "Dust of Moments");
        game.ResolveStack(1);

        Assert.Equal(1, Time(game, bolt));
        Assert.Equal(1, Time(game, watcher));
        Assert.Equal(3, Time(game, bears));
    }

    [Fact]
    public void RiftElementalRemovesOneTimeCounterFromASuspendedCardYouOwn()
    {
        var (game, me, _) = Started();
        var elemental = Put(game, Cards.Named("Rift Elemental"), 0);
        var first = Put(game, Cards.Named("Aven Riftwatcher"), 0);
        var second = Put(game, Cards.Named("Aven Riftwatcher"), 0);
        var bolt = Exiled(game, "Rift Bolt", 2);
        Settle(game);
        Assert.Equal(3, Time(game, first));
        me.Prefer.Add(TargetRef.Of(bolt));

        Activate(game, elemental);
        Settle(game);

        // One counter, from the card chosen: not one from each permanent.
        Assert.Equal(1, Time(game, bolt));
        Assert.Equal(3, Time(game, first));
        Assert.Equal(3, Time(game, second));
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(elemental)).Power);
    }

    [Fact]
    public void JhoirasTimebugOnlyChoosesYourOwnSuspendedCards()
    {
        var (game, me, _) = Started();
        var timebug = Put(game, Cards.Named("Jhoira's Timebug"), 0);
        var mine = Exiled(game, "Ancestral Vision", 1);
        var theirs = Exiled(game, "Rift Bolt", 1, player: 1);
        me.Mode = "RemoveCounters";
        me.Prefer.Add(TargetRef.Of(mine));
        me.Prefer.Add(TargetRef.Of(P0));
        var hand = game.P0().Hand.Count;

        Activate(game, timebug);

        var offered = me.Asked.OfType<ChooseTargets>().Last().Candidates;
        Assert.Contains(TargetRef.Of(mine), offered);
        Assert.DoesNotContain(TargetRef.Of(theirs), offered);

        // Its last counter off at instant speed: Ancestral Vision is cast, and its target player draws three.
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, mine));
        Assert.Equal(hand + 3, game.P0().Hand.Count);
    }

    // ---- Suspend gained in exile ---------------------------------------------------------------------------------

    [Fact]
    public void JhoiraOfTheGhitusCardGainsSuspendAndLosesACounterEachUpkeep()
    {
        var (game, _, _) = Started(yes: false);
        var jhoira = Put(game, Cards.Named("Jhoira of the Ghitu"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);

        Activate(game, jhoira);
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, bears));
        Assert.Equal(4, Time(game, bears));
        Assert.True(Game.IsSuspended(game.State, game.State.Object(bears)));

        game.PlayTurn(P0);

        Assert.Equal(3, Time(game, bears));
    }

    [Fact]
    public void TaigamCopiesTheSecondSpellAndSuspendsTheOriginal()
    {
        var (game, me, _) = Started(yes: false);
        Put(game, Cards.Named("Taigam, Master Opportunist"), 0);
        me.Prefer.Add(TargetRef.Of(P1));

        Cast(game, "Shock");
        Settle(game);
        Assert.Equal(18, game.P1().Life);

        var bolt = Cast(game, "Lightning Bolt");
        Settle(game);

        // The copy resolved; the spell itself was exiled with four time counters, and Lightning Bolt has gained suspend.
        Assert.Equal(15, game.P1().Life);
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(4, Time(game, bolt));
        Assert.True(Game.IsSuspended(game.State, game.State.Object(bolt)));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(3, Time(game, bolt));
    }

    [Fact]
    public void TaigamLeavesTheFirstSpellAlone()
    {
        var (game, me, _) = Started(yes: false);
        Put(game, Cards.Named("Taigam, Master Opportunist"), 0);
        me.Prefer.Add(TargetRef.Of(P1));

        var shock = Cast(game, "Shock");
        Settle(game);

        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Graveyard, Where(game, shock));
    }

    // ---- "If this card is suspended" ---------------------------------------------------------------------------------

    [Fact]
    public void DeepSeaKrakenLosesACounterWhenAnOpponentCastsASpell()
    {
        var (game, _, them) = Started();
        var kraken = Exiled(game, "Deep-Sea Kraken", 3);
        them.Prefer.Add(TargetRef.Of(P0));

        // Its owner's spell: nothing.
        Cast(game, "Shock");
        Settle(game);
        Assert.Equal(3, Time(game, kraken));

        Cast(game, "Shock", player: 1);
        Settle(game);
        Assert.Equal(2, Time(game, kraken));
    }

    [Fact]
    public void ACardNotSuspendedDoesNotTriggerFromExile()
    {
        var (game, _, them) = Started();
        var kraken = Exiled(game, "Deep-Sea Kraken", 0);
        them.Prefer.Add(TargetRef.Of(P0));

        Cast(game, "Shock", player: 1);
        Settle(game);

        Assert.DoesNotContain(game.Log.OfType<Triggered>(), x => x.Item.Source == kraken);
    }

    // ---- Clockspinning ---------------------------------------------------------------------------------------------

    [Fact]
    public void ClockspinningRemovesTheLastTimeCounterFromASuspendedCard()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 1);
        me.Mode = "RemoveCounters";
        me.Prefer.Add(TargetRef.Of(bolt));
        me.Prefer.Add(TargetRef.Of(P1));

        Cast(game, "Clockspinning");
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void ClockspinningPutsAnotherOfTheChosenCounterOn()
    {
        var (game, me, _) = Started();
        var bolt = Exiled(game, "Rift Bolt", 1);
        me.Mode = "PutCounters";
        me.Prefer.Add(TargetRef.Of(bolt));

        Cast(game, "Clockspinning");
        Settle(game);

        Assert.Equal(2, Time(game, bolt));
    }

    [Fact]
    public void ClockspinningTouchesOnlyTheKindOfCounterChosen()
    {
        var (game, me, _) = Started();
        var watcher = Put(game, Cards.Named("Aven Riftwatcher"), 0);
        game.Emit(new CountersChanged(watcher, "+1/+1", 2));
        Settle(game);
        // The +1/+1 counter chosen, then the first option: remove one.
        me.Mode = "+1/+1";
        me.Prefer.Add(TargetRef.Of(watcher));

        Cast(game, "Clockspinning");
        Settle(game);

        Assert.Equal(1, game.State.Object(watcher).CountersOf("+1/+1"));
        Assert.Equal(3, Time(game, watcher));
    }

    // ---- Abilities of suspended cards --------------------------------------------------------------------------------

    [Fact]
    public void GreaterGargadonIsActivatedFromExileWhileSuspended()
    {
        var (game, me, _) = Started();
        var first = Put(game, Cards.Basic("Island"), 0);
        var second = Put(game, Cards.Basic("Island"), 0);
        var gargadon = Exiled(game, "Greater Gargadon", 2);
        Settle(game);

        Activate(game, gargadon);
        Settle(game);
        Assert.Equal(1, Time(game, gargadon));
        Activate(game, gargadon);
        Settle(game);

        // Its last counter off: cast, and with haste.
        Assert.Equal(Zone.Graveyard, Where(game, first));
        Assert.Equal(Zone.Graveyard, Where(game, second));
        Assert.Equal(Zone.Battlefield, Where(game, gargadon));
        Assert.True(Characteristics.Of(game.State, game.State.Object(gargadon)).HasKeyword("Haste"));
        // On the battlefield it isn't suspended: the ability can't be activated.
        Put(game, Cards.Basic("Island"), 0);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == gargadon);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void CurseOfTheCabalGetsTwoTimeCountersWhenThePlayerSacrifices(bool sacrifices, int counters)
    {
        var (game, _, them) = Started();
        var curse = Exiled(game, "Curse of the Cabal", 1);
        var plains = Put(game, Cards.Basic("Plains"), 1);
        Settle(game);
        them.Yes = sacrifices;

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(counters, Time(game, curse));
        Assert.Equal(sacrifices ? Zone.Graveyard : Zone.Battlefield, Where(game, plains));
    }

    [Fact]
    public void RemovingACounterFromACreatureYouControlTakesItFromOneOnly()
    {
        var (game, me, _) = Started();
        var rogue = Put(game, Cards.Named("Spike Rogue"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        game.Emit(new CountersChanged(bears, "+1/+1", 1));
        Settle(game);
        Assert.Equal(2, game.State.Object(rogue).CountersOf("+1/+1"));
        me.Prefer.Add(TargetRef.Of(bears));

        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == rogue).OrderBy(x => x.Index).Last(), P0);
        Settle(game);

        Assert.Equal(0, game.State.Object(bears).CountersOf("+1/+1"));
        Assert.Equal(3, game.State.Object(rogue).CountersOf("+1/+1"));
    }
}
