namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-one: triggers on a library shuffled or searched, life paid, a permanent returned to
/// a hand, a card put into a graveyard or into exile from particular places, a permanent turned face up, a mount saddled,
/// two or more creatures blocked, a spell kicked, dice rolled and coins flipped; the lowest life total; and permissions to
/// cast from a graveyard for a cost besides the spell's own, once each turn without paying, and for a keyword's cost.
/// </summary>
public sealed class EngineRoundOneHundredFortyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no, a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
    static Game Started(int pick = 0, int? number = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(true, pick, number), new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    /// <summary>Casts a card already somewhere it may be cast from.</summary>
    static void CastFrom(Game game, ObjectId card, bool? free = null)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && (free is null || x.Free == free)), P0);
        Settle(game);
    }

    static bool Offered(Game game, ObjectId card, bool? free = null) =>
        game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && (free is null || x.Free == free));

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    [Fact]
    public void CosisTricksterGrowsWhenAnOpponentShuffles()
    {
        // "Whenever an opponent shuffles their library, you may put a +1/+1 counter on this creature."
        var game = Started();
        var trickster = Put(game, Cards.Named("Cosi's Trickster"), 0);
        game.Emit(new LibraryShuffled(P0, game.State.Player(P0).Library));
        Settle(game);
        Assert.Equal(0, game.State.Object(trickster).CountersOf("+1/+1"));
        game.Emit(new LibraryShuffled(P1, game.State.Player(P1).Library));
        Settle(game);
        Assert.Equal(1, game.State.Object(trickster).CountersOf("+1/+1"));
    }

    [Fact]
    public void ObNixilisPunishesAnOpponentWhoSearches()
    {
        // "Whenever an opponent searches their library, that player sacrifices a creature of their choice and loses 10 life."
        var game = Started();
        Put(game, Cards.Named("Ob Nixilis, Unshackled"), 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new LibrarySearched(P0));
        Settle(game);
        Assert.Equal(20, Life(game, P0));
        game.Emit(new LibrarySearched(P1));
        Settle(game);
        Assert.Equal(10, Life(game, P1));
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
    }

    [Fact]
    public void FontOfAgoniesCountsLifePaid()
    {
        // "Whenever you pay life, put that many blood counters on this enchantment."
        var game = Started();
        var font = Put(game, Cards.Named("Font of Agonies"), 0);
        game.ChangeLife(P0, -3, "lose");
        Settle(game);
        Assert.Equal(0, game.State.Object(font).CountersOf("blood"));
        game.ChangeLife(P0, -2, "cost");
        Settle(game);
        Assert.Equal(2, game.State.Object(font).CountersOf("blood"));
    }

    [Fact]
    public void RepayInKindSetsEveryLifeTotalToTheLowest()
    {
        // "Each player's life total becomes the lowest life total among all players."
        var game = Started();
        Lands(game, "Swamp", 7);
        game.ChangeLife(P0, -13, "lose");
        Cast(game, Cards.Named("Repay in Kind"));
        Assert.Equal(7, Life(game, P0));
        Assert.Equal(7, Life(game, P1));
    }

    [Fact]
    public void VitalizingCascadeGainsXPlusThree()
    {
        // "You gain X plus 3 life."
        var game = Started(number: 2);
        Lands(game, "Forest", 2);
        Lands(game, "Plains", 2);
        Cast(game, Cards.Named("Vitalizing Cascade"));
        Assert.Equal(25, Life(game, P0));
    }

    [Fact]
    public void StormfrontRidersMakesASoldierForEachCreatureReturnedToItsControllersHand()
    {
        // "When this creature enters, return two creatures you control to their owner's hand." "Whenever this creature or
        // another creature is returned to your hand from the battlefield, create a 1/1 white Soldier creature token."
        var game = Started();
        Put(game, Cub, 0);
        Put(game, Cub, 0);
        Put(game, Cards.Named("Stormfront Riders"), 0);
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).Hand.Select(game.State.Object).Count(x => x.Card.IsCreature));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
    }

    [Fact]
    public void StormfrontRidersIgnoresACreatureReturnedToAnotherHand()
    {
        var game = Started();
        var riders = Put(game, Cards.Named("Stormfront Riders"), 0);
        var ox = Put(game, Ox, 1);
        // Its own enters trigger finds nothing but itself to return.
        game.Emit(new ObjectCreated(game.State.Object(riders)));
        game.MoveToZone(ox, Zone.Hand, P1);
        game.CheckStateAndTriggers();
        Assert.DoesNotContain(game.State.Stack, x => x.Source == riders && x.Description?.Contains("soldier", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Fact]
    public void WarpedDevotionMakesThePlayerDiscard()
    {
        // "Whenever a permanent is returned to a player's hand, that player discards a card."
        var game = Started();
        Put(game, Cards.Named("Warped Devotion"), 0);
        var ox = Put(game, Ox, 1);
        var graveyard = game.State.Player(P1).Graveyard.Count;
        game.MoveToZone(ox, Zone.Hand, P1);
        Settle(game);
        Assert.Equal(graveyard + 1, game.State.Player(P1).Graveyard.Count);
        Assert.Equal(20, Life(game, P0));
    }

    [Fact]
    public void PlanarVoidExilesACardPutIntoAGraveyard()
    {
        // "Whenever another card is put into a graveyard from anywhere, exile that card."
        var game = Started();
        Put(game, Cards.Named("Planar Void"), 0);
        var cub = Put(game, Cub, 1, Zone.Hand);
        game.MoveToZone(cub, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
    }

    [Fact]
    public void SyrKonradSeesACreatureCardMilled()
    {
        // "… or a creature card is put into a graveyard from anywhere other than the battlefield … deals 1 damage to each opponent."
        var game = Started();
        Put(game, Cards.Named("Syr Konrad, the Grim"), 0);
        var forest = game.State.Player(P0).Library[0];
        game.MoveToZone(forest, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        var cub = Put(game, Cub, 0, Zone.Library);
        game.MoveToZone(cub, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void UndeadAlchemistExilesAnOpponentsMilledCreatureAndMakesAZombie()
    {
        // "Whenever a creature card is put into an opponent's graveyard from their library, exile that card and create a 2/2 black Zombie creature token."
        var game = Started();
        Put(game, Cards.Named("Undead Alchemist"), 0);
        var mine = Put(game, Cub, 0, Zone.Library);
        game.MoveToZone(mine, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        var theirs = Put(game, Cub, 1, Zone.Library);
        game.MoveToZone(theirs, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Fact]
    public void RakshasaVizierCountsCardsExiledFromItsControllersGraveyard()
    {
        // "Whenever one or more cards are put into exile from your graveyard, put that many +1/+1 counters on this creature."
        var game = Started();
        var vizier = Put(game, Cards.Named("Rakshasa Vizier"), 0);
        var first = Put(game, Cub, 0, Zone.Graveyard);
        var second = Put(game, Cub, 0, Zone.Graveyard);
        var theirs = Put(game, Cub, 1, Zone.Graveyard);
        game.MoveToZone(theirs, Zone.Exile, P1);
        Settle(game);
        Assert.Equal(0, game.State.Object(vizier).CountersOf("+1/+1"));
        game.MoveToZone(first, Zone.Exile, P0);
        game.MoveToZone(second, Zone.Exile, P0);
        Settle(game);
        Assert.Equal(2, game.State.Object(vizier).CountersOf("+1/+1"));
    }

    [Fact]
    public void StonebindersFamiliarGrowsOnceATurnWhenCardsAreExiled()
    {
        // "Whenever one or more cards are put into exile during your turn, put a +1/+1 counter on this creature. This ability triggers only once each turn."
        var game = Started();
        var familiar = Put(game, Cards.Named("Stonebinder's Familiar"), 0);
        var first = Put(game, Cub, 1, Zone.Graveyard);
        var second = Put(game, Cub, 1, Zone.Graveyard);
        game.MoveToZone(first, Zone.Exile, P1);
        Settle(game);
        Assert.Equal(1, game.State.Object(familiar).CountersOf("+1/+1"));
        game.MoveToZone(second, Zone.Exile, P1);
        Settle(game);
        Assert.Equal(1, game.State.Object(familiar).CountersOf("+1/+1"));
    }

    [Fact]
    public void KetramoseDrawsWhenCardsAreExiledOnItsControllersTurn()
    {
        // "Whenever one or more cards are put into exile from graveyards and/or the battlefield during your turn, you draw a card and lose 1 life."
        var game = Started();
        Put(game, Cards.Named("Ketramose, the New Dawn"), 0);
        var cub = Put(game, Cub, 1, Zone.Graveyard);
        var held = Put(game, Cub, 1, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;
        game.MoveToZone(held, Zone.Exile, P1);
        Settle(game);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        game.MoveToZone(cub, Zone.Exile, P1);
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(19, Life(game, P0));
    }

    [Fact]
    public void FleshReaverHurtsItsControllerAsMuchAsItDealt()
    {
        // "Whenever this creature deals damage to a creature or opponent, this creature deals that much damage to you."
        var game = Started();
        var reaver = Put(game, Cards.Named("Flesh Reaver"), 0);
        game.DealDamage(reaver, TargetRef.Of(P1), 3, combat: false);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(17, Life(game, P0));
    }

    [Fact]
    public void GrowingDreadPutsACounterOnAPermanentTurnedFaceUp()
    {
        // "Whenever you turn a permanent face up, put a +1/+1 counter on it."
        var game = Started();
        Put(game, Cards.Named("Growing Dread"), 0);
        Settle(game);
        var ox = Put(game, Ox, 0, Zone.Library);
        game.Manifest(ox, P0);
        game.TurnUp(ox, pay: false);
        Settle(game);
        Assert.False(game.State.Object(ox).FaceDown);
        Assert.Equal(1, game.State.Object(ox).CountersOf("+1/+1"));
    }

    [Fact]
    public void ErdwalIlluminatorInvestigatesAgain()
    {
        // "Whenever you investigate for the first time each turn, investigate an additional time."
        var game = Started();
        Lands(game, "Plains", 1);
        Put(game, Cards.Named("Erdwal Illuminator"), 0);
        Cast(game, Cards.Named("Thraben Inspector"));
        Settle(game);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
    }

    [Fact]
    public void LairwatchGiantGainsFirstStrikeBlockingTwo()
    {
        // "Whenever this creature blocks two or more creatures, it gains first strike until end of turn."
        var game = Started();
        var giant = Put(game, Cards.Named("Lairwatch Giant"), 0);
        var first = Put(game, Cub, 1);
        var second = Put(game, Cub, 1);
        game.Emit(new BlockersDeclared(P0, [(giant, first)]));
        Settle(game);
        Assert.False(Traits(game, giant).HasKeyword("FirstStrike"));
        game.Emit(new BlockersDeclared(P0, [(giant, first), (giant, second)]));
        Settle(game);
        Assert.True(Traits(game, giant).HasKeyword("FirstStrike"));
    }

    [Fact]
    public void StubbornBurrowfiendGrowsTheFirstTimeItIsSaddledEachTurn()
    {
        // "Whenever this creature becomes saddled for the first time each turn, mill two cards, then this creature gets +X/+X
        // until end of turn, where X is the number of creature cards in your graveyard."
        var game = Started();
        var fiend = Put(game, Cards.Named("Stubborn Burrowfiend"), 0);
        var power = Traits(game, fiend).Power;
        Put(game, Cub, 0, Zone.Library);
        Put(game, Cub, 0, Zone.Library);
        game.Emit(new ChoiceRecorded(fiend, "SaddledTurn", game.State.Turn.ToString()));
        Settle(game);
        Assert.Equal(power + 2, Traits(game, fiend).Power);
        game.Emit(new ChoiceRecorded(fiend, "SaddledTurn", game.State.Turn.ToString()));
        Settle(game);
        Assert.Equal(power + 2, Traits(game, fiend).Power);
    }

    [Fact]
    public void SaprolingInfestationSeesASpellKicked()
    {
        // "Whenever a player kicks a spell, you create a 1/1 green Saproling creature token."
        var game = Started();
        Lands(game, "Mountain", 6);
        Put(game, Cards.Named("Saproling Infestation"), 0);
        Cast(game, Cards.Named("Shock"));
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Cast(game, Cards.Named("Burst Lightning"));
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Fact]
    public void BrazenDwarfPingsWhenItsControllerRollsDice()
    {
        // "Whenever you roll one or more dice, this creature deals 1 damage to each opponent."
        var game = Started();
        Put(game, Cards.Named("Brazen Dwarf"), 0);
        game.Emit(new MTGEngine.Core.ChoiceMade(P1, "d20", "7"));
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        game.Emit(new MTGEngine.Core.ChoiceMade(P0, "may", "yes"));
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        game.Emit(new MTGEngine.Core.ChoiceMade(P0, "d20", "7"));
        Settle(game);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void ChanceEncounterCountsCoinFlipsWon()
    {
        // "Whenever you win a coin flip, put a luck counter on this enchantment."
        var game = Started();
        var encounter = Put(game, Cards.Named("Chance Encounter"), 0);
        game.Emit(new MTGEngine.Core.ChoiceMade(P0, "flip", "lost"));
        Settle(game);
        Assert.Equal(0, game.State.Object(encounter).CountersOf("luck"));
        game.Emit(new MTGEngine.Core.ChoiceMade(P0, "flip", "won"));
        Settle(game);
        Assert.Equal(1, game.State.Object(encounter).CountersOf("luck"));
    }

    [Fact]
    public void VirtueOfCourageExilesCardsForNoncombatDamage()
    {
        // "Whenever a source you control deals noncombat damage to an opponent, you may exile that many cards from the top of your library."
        var game = Started();
        Put(game, Cards.Named("Virtue of Courage // Embereth Blaze"), 0);
        var cub = Put(game, Cub, 0);
        game.DealDamage(cub, TargetRef.Of(P1), 2, combat: true);
        Settle(game);
        Assert.Empty(game.State.Player(P0).Exile);
        game.DealDamage(cub, TargetRef.Of(P1), 2, combat: false);
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).Exile.Count);
    }

    [Fact]
    public void FestivalOfEmbersCastsFromTheGraveyardForALifeMore()
    {
        // "During your turn, you may cast instant and sorcery spells from your graveyard by paying 1 life in addition to their other costs."
        var game = Started();
        Put(game, Cards.Named("Festival of Embers"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        game.Emit(new ZoneMoved(shock, Zone.Hand, Zone.Graveyard, P0));
        Assert.False(Offered(game, shock));
        Lands(game, "Mountain", 1);
        CastFrom(game, shock);
        Assert.Equal(19, Life(game, P0));
        Assert.Equal(18, Life(game, P1));
        // "If a card or token would be put into your graveyard from anywhere, exile it instead."
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
    }

    [Fact]
    public void MaestrosAscendancyCastsFromTheGraveyardOnceATurnForACreature()
    {
        // "Once during each of your turns, you may cast an instant or sorcery spell from your graveyard by sacrificing a creature in addition to paying its other costs."
        var game = Started();
        Put(game, Cards.Named("Maestros Ascendancy"), 0);
        Lands(game, "Mountain", 2);
        var first = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var second = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Assert.False(Offered(game, first));
        var cub = Put(game, Cub, 0);
        Put(game, Cub, 0);
        CastFrom(game, first);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);
        Assert.False(Offered(game, second));
        // The next turn it is offered again.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.True(Offered(game, second));
    }

    [Fact]
    public void NoctisCastsAnArtifactFromTheGraveyardForThreeLife()
    {
        // "You may cast artifact spells from your graveyard by paying 3 life in addition to paying their other costs. If you
        // cast a spell this way, that artifact enters with a finality counter on it."
        var game = Started();
        Put(game, Cards.Named("Noctis, Prince of Lucis"), 0);
        var mox = Put(game, Cards.Named("Mox Amber"), 0, Zone.Graveyard);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Lands(game, "Mountain", 1);
        Assert.False(Offered(game, shock));
        CastFrom(game, mox);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal(Zone.Battlefield, game.State.Object(mox).Zone);
        Assert.Equal(1, game.State.Object(mox).CountersOf("finality"));
    }

    [Fact]
    public void ZaffaiCastsOneInstantOrSorceryFreeEachTurn()
    {
        // "Once during each of your turns, you may cast an instant or sorcery spell from your hand without paying its mana cost."
        var game = Started();
        Put(game, Cards.Named("Zaffai and the Tempests"), 0);
        var first = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var cub = Put(game, Cub, 0, Zone.Hand);
        Assert.False(Offered(game, cub));
        CastFrom(game, first, free: true);
        Assert.Equal(18, Life(game, P1));
        Assert.False(Offered(game, second));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.False(Offered(game, second));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.True(Offered(game, second, free: true));
    }

    [Fact]
    public void OneWithTheMultiverseCastsTheTopCardFreeOnceATurn()
    {
        // "Once during each of your turns, you may cast a spell from your hand or the top of your library without paying its mana cost."
        var game = Started();
        Put(game, Cards.Named("One with the Multiverse"), 0);
        var held = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var top = Put(game, Cards.Named("Shock"), 0, Zone.Library);
        Assert.True(Offered(game, held, free: true));
        CastFrom(game, top, free: true);
        Assert.Equal(18, Life(game, P1));
        Assert.False(Offered(game, held));
    }

    [Fact]
    public void TenaciousUnderdogIsCastFromTheGraveyardForItsBlitzCost()
    {
        // "Blitz—{2}{B}{B}, pay 2 life." "You may cast this card from your graveyard using its blitz ability."
        var game = Started();
        var underdog = Put(game, Cards.Named("Tenacious Underdog"), 0, Zone.Graveyard);
        Lands(game, "Swamp", 3);
        Assert.False(Offered(game, underdog));
        Lands(game, "Swamp", 1);
        CastFrom(game, underdog);
        Assert.Equal(Zone.Battlefield, game.State.Object(underdog).Zone);
        Assert.Equal(18, Life(game, P0));
        Assert.True(Traits(game, underdog).HasKeyword("Haste"));
    }

    [Fact]
    public void TimelineCullerIsCastFromTheGraveyardForItsWarpCost()
    {
        // "You may cast this card from your graveyard using its warp ability." "Warp—{B}, pay 2 life."
        var game = Started();
        var culler = Put(game, Cards.Named("Timeline Culler"), 0, Zone.Graveyard);
        Assert.False(Offered(game, culler));
        Lands(game, "Swamp", 1);
        CastFrom(game, culler);
        Assert.Equal(Zone.Battlefield, game.State.Object(culler).Zone);
        Assert.Equal(18, Life(game, P0));
    }

    static void Kill(Game game, ObjectId creature)
    {
        game.DealDamage(null, TargetRef.Of(creature), 9, combat: false);
        Settle(game);
    }

    [Fact]
    public void RestInPeaceExilesADyingCreatureAndAResolvedSpell()
    {
        // "If a card or token would be put into a graveyard from anywhere, exile it instead."
        var game = Started();
        Put(game, Cards.Named("Rest in Peace"), 0);
        Settle(game);
        Lands(game, "Mountain", 1);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        Kill(game, mine);
        Kill(game, theirs);
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        var shock = Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
        var held = Put(game, Cub, 1, Zone.Hand);
        game.MoveToZone(held, Zone.Graveyard, P1);
        Assert.Equal(Zone.Exile, game.State.Object(held).Zone);
    }

    [Fact]
    public void LeylineOfTheVoidExilesOnlyAnOpponentsCards()
    {
        // "If a card would be put into an opponent's graveyard from anywhere, exile it instead."
        var game = Started();
        Put(game, Cards.Named("Leyline of the Void"), 0);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        Kill(game, mine);
        Kill(game, theirs);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void DryadMilitantExilesAResolvedInstantButNotACreature()
    {
        // "If an instant or sorcery card would be put into a graveyard from anywhere, exile it instead."
        var game = Started();
        Put(game, Cards.Named("Dryad Militant"), 0);
        Lands(game, "Mountain", 1);
        var cub = Put(game, Cub, 1);
        Kill(game, cub);
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);
        var shock = Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
    }

    [Fact]
    public void YawgmothsWillExilesItsCastersCardsForTheTurn()
    {
        // "If a card would be put into your graveyard from anywhere this turn, exile that card instead."
        var game = Started();
        Lands(game, "Swamp", 3);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        var will = Cast(game, Cards.Named("Yawgmoth's Will"));
        Assert.Equal(Zone.Exile, game.State.Object(will).Zone);
        Kill(game, mine);
        Kill(game, theirs);
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void FestivalOfEmbersLeavesAnOpponentsGraveyardAlone()
    {
        // "If a card or token would be put into your graveyard from anywhere, exile it instead."
        var game = Started();
        Put(game, Cards.Named("Festival of Embers"), 0);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        Kill(game, mine);
        Kill(game, theirs);
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Astrologian's Planisphere", "Brazen Dwarf", "Brokkos, Apex of Forever", "Chance Encounter", "Cosi's Trickster", "Eiganjo Uprising", "Erdwal Illuminator",
                     "Festival of Embers", "Feywild Trickster", "Flesh Reaver", "Font of Agonies", "Growing Dread", "Karplusan Minotaur", "Ketramose, the New Dawn", "Lairwatch Giant",
                     "Maestros Ascendancy", "Noctis, Prince of Lucis", "Ob Nixilis, Unshackled", "One with the Multiverse", "Planar Void", "Rakshasa Vizier", "Repay in Kind",
                     "Saproling Infestation", "Stonebinder's Familiar", "Stormfront Riders", "Stubborn Burrowfiend", "Syr Konrad, the Grim", "Tenacious Underdog", "Timeline Culler",
                     "Undead Alchemist", "Virtue of Courage // Embereth Blaze", "Vitalizing Cascade", "Warped Devotion", "Zaffai and the Tempests",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
