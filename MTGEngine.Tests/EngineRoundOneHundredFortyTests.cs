namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty: triggers on scrying, getting energy, combat damage to a player, becoming renowned,
/// counters removed, a permanent returned to hand and a curse's player being hit; a number and a player chosen; one of
/// several destroyed at random; lands that enter untapped; mana of a color among permanents; and what happens as a
/// permanent is turned face up.
/// </summary>
public sealed class EngineRoundOneHundredFortyTests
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

    static void Activate(Game game, ObjectId source, int? index = null)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && (index is null || x.Index == index)), P0);
        Settle(game);
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void FlamespeakerAdeptGrowsWhenItsControllerScries()
    {
        // "Whenever you scry, this creature gets +2/+0 and gains first strike until end of turn."
        var game = Started();
        var adept = Put(game, Cards.Named("Flamespeaker Adept"), 0);
        var power = Traits(game, adept).Power;
        game.Emit(new Scryed(P1, [], []));
        Settle(game);
        Assert.Equal(power, Traits(game, adept).Power);
        game.Emit(new Scryed(P0, [], [], Surveil: true));
        Settle(game);
        Assert.Equal(power, Traits(game, adept).Power);
        game.Emit(new Scryed(P0, [], []));
        Settle(game);
        Assert.Equal(power + 2, Traits(game, adept).Power);
        Assert.True(Traits(game, adept).HasKeyword("FirstStrike"));
    }

    [Fact]
    public void FabricationModulePutsACounterWhenItsControllerGetsEnergy()
    {
        // "Whenever you get one or more {E}, put a +1/+1 counter on target creature you control." "{4}, {T}: You get {E}."
        var game = Started();
        Lands(game, "Forest", 4);
        var module = Put(game, Cards.Named("Fabrication Module"), 0);
        var cub = Put(game, Cub, 0);
        Activate(game, module);
        Settle(game);
        Assert.Equal(1, game.State.Object(cub).CountersOf("+1/+1"));
    }

    [Fact]
    public void SwarmbornGiantIsSacrificedWhenItsControllerIsDealtCombatDamage()
    {
        // "When you're dealt combat damage, sacrifice this creature."
        var game = Started();
        var giant = Put(game, Cards.Named("Swarmborn Giant"), 0);
        var attacker = Put(game, Cub, 1);
        game.DealDamage(attacker, TargetRef.Of(P0), 1, combat: false);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(giant).Zone);
        game.DealDamage(attacker, TargetRef.Of(P0), 1, combat: true);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(giant).Zone);
    }

    [Fact]
    public void ValeronWardensDrawsWhenACreatureBecomesRenowned()
    {
        // "Whenever a creature you control becomes renowned, draw a card."
        var game = Started();
        Put(game, Cards.Named("Valeron Wardens"), 0);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        game.Emit(new ChoiceRecorded(theirs, "Renowned", "true"));
        Settle(game);
        Assert.Empty(game.State.Player(P0).Hand);
        game.Emit(new ChoiceRecorded(mine, "Renowned", "true"));
        Settle(game);
        Assert.Single(game.State.Player(P0).Hand);
    }

    [Fact]
    public void ProteanHydraGetsTwoCountersForEachOneRemoved()
    {
        // "Whenever a +1/+1 counter is removed from this creature, put two +1/+1 counters on it at the beginning of the next end step."
        var game = Started();
        var hydra = Put(game, Cards.Named("Protean Hydra"), 0);
        game.Emit(new CountersChanged(hydra, "+1/+1", 3));
        game.Emit(new CountersChanged(hydra, "+1/+1", -2));
        Settle(game);
        Assert.Equal(1, game.State.Object(hydra).CountersOf("+1/+1"));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(5, game.State.Object(hydra).CountersOf("+1/+1"));
    }

    [Fact]
    public void ChandraFireArtisanDealsDamageForTheLoyaltyRemoved()
    {
        // "Whenever one or more loyalty counters are removed from Chandra, she deals that much damage to target opponent or planeswalker."
        var game = Started();
        var chandra = Put(game, Cards.Named("Chandra, Fire Artisan"), 0);
        var life = game.State.Player(P1).Life;
        game.Emit(new CountersChanged(chandra, "loyalty", -2));
        Settle(game);
        Assert.Equal(life - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void JusticeGrowsWhenAnotherPermanentIsReturnedToHand()
    {
        // "Whenever another nonland permanent you control is returned to its owner's hand, put a +1/+1 counter on Justice."
        var game = Started();
        // (As Justice enters it returns the other player's creature.)
        Put(game, Ox, 1);
        var justice = Put(game, Cards.Named("Justice, Vance Astrovik"), 0);
        Settle(game);
        var cub = Put(game, Cub, 0);
        var land = Put(game, Cards.Basic("Forest"), 0);
        var theirs = Put(game, Cub, 1);
        game.MoveToZone(land, Zone.Hand);
        game.MoveToZone(theirs, Zone.Hand);
        Settle(game);
        Assert.Equal(0, game.State.Object(justice).CountersOf("+1/+1"));
        game.MoveToZone(cub, Zone.Hand);
        Settle(game);
        Assert.Equal(1, game.State.Object(justice).CountersOf("+1/+1"));
    }

    [Fact]
    public void CurseOfStalkedPreyGrowsWhatHitsTheEnchantedPlayer()
    {
        // "Whenever a creature deals combat damage to enchanted player, put a +1/+1 counter on that creature."
        var game = Started();
        Lands(game, "Mountain", 2);
        var curse = Cast(game, Cards.Named("Curse of Stalked Prey"));
        Assert.Equal(P1, game.State.Object(curse).AttachedToPlayer);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        game.DealDamage(theirs, TargetRef.Of(P0), 1, combat: true);
        Settle(game);
        Assert.Equal(0, game.State.Object(theirs).CountersOf("+1/+1"));
        game.DealDamage(mine, TargetRef.Of(P1), 1, combat: true);
        Settle(game);
        Assert.Equal(1, game.State.Object(mine).CountersOf("+1/+1"));
    }

    [Fact]
    public void UndiscoveredParadiseReturnsDuringItsControllersNextUntapStep()
    {
        // "{T}: Add one mana of any color. During your next untap step, as you untap your permanents, return this land to its owner's hand."
        var game = Started();
        var paradise = Put(game, Cards.Named("Undiscovered Paradise"), 0);
        Activate(game, paradise);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);
        Assert.Equal(Zone.Battlefield, game.State.Object(paradise).Zone);
        game.PlayTurn(P1);
        Assert.Equal(Zone.Battlefield, game.State.Object(paradise).Zone);
        var since = game.Log.Count;
        game.PlayTurn(P0);
        var beforeUpkeep = game.Log.Skip(since).TakeWhile(e => e is not StepBegan { Step: Step.Upkeep }).ToList();
        Assert.Contains(beforeUpkeep.OfType<ZoneMoved>(), move => move.Object == paradise && move.To == Zone.Hand);
        Assert.DoesNotContain(game.Log.Skip(since).OfType<Triggered>(), trigger => trigger.Item.Source == paradise);
    }

    [Fact]
    public void VoidDestroysAndDiscardsByTheNumberChosen()
    {
        // "Choose a number. Destroy all artifacts and creatures with mana value equal to that number. Then target player reveals their hand and discards all nonland cards with mana value equal to the number."
        var game = Started(number: 2);
        Lands(game, "Swamp", 4);
        Lands(game, "Mountain", 1);
        var myOx = Put(game, Ox, 0);
        var theirOx = Put(game, Ox, 1);
        var theirCub = Put(game, Cub, 1);
        var heldOx = Put(game, Ox, 1, Zone.Hand);
        var heldCub = Put(game, Cub, 1, Zone.Hand);
        Cast(game, Cards.Named("Void"));
        Assert.Equal(Zone.Graveyard, game.State.Object(myOx).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirOx).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(theirCub).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(heldOx).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(heldCub).Zone);
    }

    [Fact]
    public void ExpelTheInterlopersDestroysByPower()
    {
        // "Choose a number between 0 and 10. Destroy all creatures with power greater than or equal to the chosen number."
        var game = Started(number: 2);
        Lands(game, "Plains", 5);
        var ox = Put(game, Ox, 1);
        var cub = Put(game, Cub, 1);
        Cast(game, Cards.Named("Expel the Interlopers"));
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void StuffyDollPassesItsDamageToTheChosenPlayer(int pick)
    {
        // "As this creature enters, choose a player." "Whenever this creature is dealt damage, it deals that much damage to the chosen player." "{T}: This creature deals 1 damage to itself."
        var game = Started(pick: pick);
        Lands(game, "Forest", 5);
        var doll = Cast(game, Cards.Named("Stuffy Doll"));
        Assert.Equal(pick.ToString(), game.State.Object(doll).Chosen("Player"));
        var life = game.State.Player(new PlayerId(pick)).Life;
        game.DealDamage(doll, TargetRef.Of(doll), 3, combat: false);
        Settle(game);
        Assert.Equal(life - 3, game.State.Player(new PlayerId(pick)).Life);
        Assert.Equal(20, game.State.Player(new PlayerId(1 - pick)).Life);
    }

    [Fact]
    public void ValleymakerGivesTheChosenPlayerTheMana()
    {
        // "{T}, Sacrifice a Forest: Choose a player. That player adds {G}{G}{G}."
        var game = Started(pick: 1);
        Lands(game, "Forest", 1);
        var valleymaker = Put(game, Cards.Named("Valleymaker"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == valleymaker), P0);
        Settle(game);
        Assert.Equal(3, game.State.Player(P1).Pool.Total);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void WildSwingDestroysOneOfTheThreeAtRandom()
    {
        // "Choose three target nonenchantment permanents. Destroy one of them at random."
        var game = Started();
        Lands(game, "Mountain", 4);
        var theirs = new[] { Put(game, Cub, 1), Put(game, Ox, 1), Put(game, Cub, 1) };
        Cast(game, Cards.Named("Wild Swing"));
        Assert.Equal(1, theirs.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
        Assert.Equal(4, game.State.Battlefield.Count(x => x.Controller == P0));
    }

    [Fact]
    public void SpelunkingHasLandsEnterUntapped()
    {
        // "Lands you control enter untapped."
        var game = Started();
        var before = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        game.MoveToZone(before, Zone.Battlefield, P0, tapped: true);
        Assert.True(game.State.Object(before).Tapped);
        Put(game, Cards.Named("Spelunking"), 0);
        var mine = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        game.MoveToZone(mine, Zone.Battlefield, P0, tapped: true);
        Assert.False(game.State.Object(mine).Tapped);
        var theirs = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        game.MoveToZone(theirs, Zone.Battlefield, P1, tapped: true);
        Assert.True(game.State.Object(theirs).Tapped);
        var creature = Put(game, Cub, 0, Zone.Hand);
        game.MoveToZone(creature, Zone.Battlefield, P0, tapped: true);
        Assert.True(game.State.Object(creature).Tapped);
    }

    [Fact]
    public void AdamaroIsAsBigAsTheFullestOpposingHand()
    {
        // "Adamaro's power and toughness are each equal to the number of cards in the hand of the opponent with the most cards in hand."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cub, 1, Zone.Hand);
        Put(game, Cub, 0, Zone.Hand);
        var adamaro = Put(game, Cards.Named("Adamaro, First to Desire"), 0);
        Assert.Equal((3, 3), (Traits(game, adamaro).Power, Traits(game, adamaro).Toughness));
    }

    [Fact]
    public void MalignusIsHalfTheHighestOpposingLifeTotal()
    {
        // "Malignus's power and toughness are each equal to half the highest life total among your opponents, rounded up."
        var game = Started();
        var malignus = Put(game, Cards.Named("Malignus"), 0);
        Assert.Equal(10, Traits(game, malignus).Power);
        game.ChangeLife(P1, -5, null);
        Assert.Equal((8, 8), (Traits(game, malignus).Power, Traits(game, malignus).Toughness));
    }

    [Fact]
    public void MoxAmberMakesAColorAmongLegendaryCreatures()
    {
        // "{T}: Add one mana of any color among legendary creatures and planeswalkers you control."
        var game = Started();
        var mox = Put(game, Cards.Named("Mox Amber"), 0);
        Assert.Empty(ManaPayment.Produces(game.State, game.State.Object(mox)));
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.Empty(ManaPayment.Produces(game.State, game.State.Object(mox)));
        Put(game, new CardDefinition("Hero", ManaCost.Parse("{R}"), ["Legendary"], ["Creature"], [], 2, 2, null, [], [], [Color.Red]), 0);
        Assert.Equal([Color.Red], ManaPayment.Produces(game.State, game.State.Object(mox)));
        // The mox pays for a red spell.
        var spell = Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(mox).Tapped);
    }

    [Fact]
    public void HoodedHydraGetsFiveCountersAsItIsTurnedFaceUp()
    {
        // "As this creature is turned face up, put five +1/+1 counters on it."
        var game = Started();
        var hydra = Put(game, Cards.Named("Hooded Hydra"), 0, Zone.Library);
        game.Manifest(hydra, P0);
        Assert.True(game.State.Object(hydra).FaceDown);
        game.TurnUp(hydra, pay: false);
        Assert.False(game.State.Object(hydra).FaceDown);
        Assert.Equal(5, game.State.Object(hydra).CountersOf("+1/+1"));
    }

    [Fact]
    public void UnderTheSkinManifestsDread()
    {
        // "Manifest dread. You may return a permanent card from your graveyard to your hand."
        var game = Started();
        Lands(game, "Forest", 3);
        Put(game, Ox, 0, Zone.Library);
        Put(game, Ox, 0, Zone.Library);
        Cast(game, Cards.Named("Under the Skin"));
        Assert.Single(game.State.Battlefield, x => x.FaceDown && x.Controller == P0);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Adamaro, First to Desire", "Betor, Kin to All", "Bubble Smuggler", "Chandra, Fire Artisan", "Curse of Hospitality", "Curse of Stalked Prey", "Daring Discovery",
                     "Dawnsire, Sunstar Dreadnought", "Expel the Interlopers", "Fabrication Module", "Fblthp, Impossibly Lost", "Flamespeaker Adept", "Haphazard Bombardment", "Hooded Hydra",
                     "Justice, Vance Astrovik", "Knowledge and Power", "Malignus", "Mox Amber", "Plaza of Heroes", "Protean Hydra", "Relic Seeker", "Spelunking", "Stuffy Doll", "Swarmborn Giant",
                     "Tameshi, Reality Architect", "Teferi, Who Slows the Sunset", "Territorial Gorger", "The Wandering Minstrel", "Under the Skin", "Undiscovered Paradise", "Unnerving Grasp",
                     "Valeron Wardens", "Valleymaker", "Void", "Walk with the Ancestors", "Wild Swing",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
