using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-three: thirty-one cards each waiting on one small reading. Triggers on a library
/// shuffled by a spell or ability, on a named token created, on a clash won, on evolving, training, enlisting and
/// fighting, on a boast ability activated and a gift given, and on damage dealt to one or more creatures; "when this
/// creature has flying" as a state trigger; "you both own and control" and "you own or control"; kicked twice; an
/// additional seven creatures blocked; even mana values; mana of the exiled card's colors; and keywords said after what
/// a creature becomes or a token is.
/// </summary>
public sealed class EngineRoundOneHundredFortyThreeTests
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

    /// <summary>Player 0 attacks with everything or with nothing; player 1 blocks or doesn't.</summary>
    static Game Fighting(bool attacks = true, bool blocks = false) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: attacks), new GreedyAgent(attacks: false, blocks: blocks), 0);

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

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    [Fact]
    public void PsychogenicProbeDamagesWhoeverShuffles()
    {
        // "Whenever a spell or ability causes a player to shuffle their library, this artifact deals 2 damage to that player."
        var game = Started();
        Put(game, Cards.Named("Psychogenic Probe"), 0);
        Lands(game, "Forest", 2);
        Cast(game, Cards.Named("Rampant Growth"));
        Settle(game);
        Assert.Equal(18, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void VoldarenBloodcasterTransformsAtTheFifthBloodToken()
    {
        // "Whenever you create a Blood token, if you control five or more Blood tokens, transform this creature."
        var game = Started();
        var caster = Put(game, Cards.Named("Voldaren Bloodcaster // Bloodbat Summoner"), 0);
        for (var i = 0; i < 4; i++)
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Blood"), P0);
        Settle(game);
        Assert.False(game.State.Object(caster).Transformed);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Blood"), P0);
        Settle(game);
        Assert.True(game.State.Object(caster).Transformed);
    }

    [Fact]
    public void SylvanEchoesDrawsWhenAClashIsWon()
    {
        // "Whenever you clash and win, you may draw a card."
        var game = Started();
        Put(game, Cards.Named("Sylvan Echoes"), 0);
        Lands(game, "Mountain", 2);
        var cub = Put(game, Cub, 1);
        Put(game, Ox, 0, Zone.Library);
        var before = Hand(game, P0);
        Cast(game, Cards.Named("Lash Out"));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);
        Assert.Equal(before + 1, Hand(game, P0));
    }

    [Fact]
    public void RenegadeKrasisSpreadsCountersWhenItEvolves()
    {
        // "Whenever this creature evolves, put a +1/+1 counter on each other creature you control with a +1/+1 counter on it."
        var game = Started();
        var krasis = Put(game, Cards.Named("Renegade Krasis"), 0);
        var cub = Put(game, Cub, 0);
        var bare = Put(game, Bear(), 0);
        Settle(game);
        game.Emit(new CountersChanged(cub, "+1/+1", 1));
        Settle(game);
        Put(game, Cards.Vanilla("Wurm", "{4}{G}{G}", 6, 6), 0);
        Settle(game);
        Settle(game);
        Assert.Equal(1, game.State.Object(krasis).CountersOf("+1/+1"));
        Assert.Equal(2, game.State.Object(cub).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(bare).CountersOf("+1/+1"));
    }

    [Fact]
    public void SaviorOfOllenbockExilesWhenItTrains()
    {
        // "Whenever this creature trains, exile up to one other target creature from the battlefield or creature card from a graveyard."
        var game = Started();
        var savior = Put(game, Cards.Named("Savior of Ollenbock"), 0);
        var ox = Put(game, Ox, 0);
        var cub = Put(game, Cub, 1);
        game.Emit(new AttackersDeclared(P0, [savior, ox]));
        Settle(game);
        Settle(game);
        Assert.Equal(1, game.State.Object(savior).CountersOf("+1/+1"));
        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
    }

    [Fact]
    public void SaviorOfOllenbockAttackingAloneDoesntTrain()
    {
        var game = Started();
        var savior = Put(game, Cards.Named("Savior of Ollenbock"), 0);
        var cub = Put(game, Cub, 1);
        game.Emit(new AttackersDeclared(P0, [savior]));
        Settle(game);
        Settle(game);
        Assert.Equal(0, game.State.Object(savior).CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
    }

    [Fact]
    public void FoeRazerRegentGrowsAfterItFights()
    {
        // "Whenever a creature you control fights, put two +1/+1 counters on it at the beginning of the next end step."
        var game = Started();
        Lands(game, "Forest", 7);
        var cub = Put(game, Cub, 1);
        var regent = Cast(game, Cards.Named("Foe-Razer Regent"));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);
        Assert.Equal(0, game.State.Object(regent).CountersOf("+1/+1"));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(2, game.State.Object(regent).CountersOf("+1/+1"));
    }

    [Fact]
    public void GuardianOfNewBenaliaScriesWhenItEnlists()
    {
        // "Whenever this creature enlists a creature, scry 2."
        var game = Started();
        var guardian = Put(game, Cards.Named("Guardian of New Benalia"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new AttackersDeclared(P0, [guardian]));
        Settle(game);
        Settle(game);
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Contains(game.Log.OfType<KeywordActionTaken>(), x => x.Keyword == "Scry");
    }

    [Fact]
    public void FrenziedRaiderGrowsWhenABoastAbilityIsActivated()
    {
        // "Whenever you activate a boast ability, put a +1/+1 counter on this creature."
        var game = Started();
        var raider = Put(game, Cards.Named("Frenzied Raider"), 0);
        var usher = Put(game, Cards.Named("Usher of the Fallen"), 0);
        Lands(game, "Plains", 2);
        game.Emit(new AttackersDeclared(P0, [usher]));
        Settle(game);
        Activate(game, usher);
        Settle(game);
        Assert.Equal(1, game.State.Object(raider).CountersOf("+1/+1"));
        Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Fact]
    public void JollyGerbilsDrawsWhenAGiftIsGiven()
    {
        // "Whenever you give a gift, draw a card."
        var game = Started();
        Put(game, Cards.Named("Jolly Gerbils"), 0);
        Lands(game, "Plains", 3);
        var mine = Hand(game, P0);
        var theirs = Hand(game, P1);
        Cast(game, Cards.Named("Dewdrop Cure"));
        Settle(game);
        Assert.Equal(theirs + 1, Hand(game, P1));
        Assert.Equal(mine + 1, Hand(game, P0));
    }

    [Fact]
    public void BriarbridgePatrolInvestigatesOnceForAllTheCreaturesItDamaged()
    {
        // "Whenever this creature deals damage to one or more creatures, investigate."
        var game = Started();
        var patrol = Put(game, Cards.Named("Briarbridge Patrol"), 0);
        var first = Put(game, Ox, 1);
        var second = Put(game, Ox, 1);
        game.DealDamage(patrol, TargetRef.Of(first), 1, combat: false);
        game.DealDamage(patrol, TargetRef.Of(second), 1, combat: false);
        Settle(game);
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Fact]
    public void ArashinWarBeastManifestsAfterCombatDamageToABlocker()
    {
        // "Whenever this creature deals combat damage to one or more blocking creatures, manifest the top card of your library."
        var game = Started();
        var beast = Put(game, Cards.Named("Arashin War Beast"), 0);
        var blocker = Put(game, Ox, 1);
        game.Emit(new AttackersDeclared(P0, [beast]));
        game.Emit(new BlockersDeclared(P1, [(blocker, beast)]));
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.FaceDown);
        game.DealDamage(beast, TargetRef.Of(blocker), 5, combat: true);
        Settle(game);
        Assert.Single(game.State.Battlefield, x => x.FaceDown && x.Controller == P0);
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void DesertNomadsWalkPastADefenderWithADesert(bool blockable, int life)
    {
        // "Desertwalk": can't be blocked as long as defending player controls a Desert.
        var game = Fighting(blocks: true);
        Put(game, Cards.Named("Desert Nomads"), 0);
        Put(game, Ox, 1);
        if (!blockable)
            Put(game, Cards.Named("Desert"), 1);

        game.PlayTurn(P0);

        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void FigureOfDestinyBecomesAnAvatarWithFlyingAndFirstStrike()
    {
        // "… it becomes a Kithkin Spirit Warrior Avatar with base power and toughness 8/8, flying, and first strike."
        var game = Started();
        var figure = Put(game, Cards.Named("Figure of Destiny"), 0);
        Lands(game, "Mountain", 10);
        Activate(game, figure, 0);
        Activate(game, figure, 1);
        Assert.Equal(4, Traits(game, figure).Power);
        Assert.False(Traits(game, figure).HasKeyword("Flying"));
        Activate(game, figure, 2);
        var traits = Traits(game, figure);
        Assert.Equal((8, 8), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("FirstStrike"));
        Assert.Contains("Avatar", traits.Subtypes);
    }

    [Fact]
    public void TheComingOfGalactusMakesATokenWithItsKeywordsAndItsAbility()
    {
        // "IV — Create Galactus, a legendary 16/16 black Elder Alien creature token with flying, trample, and 'Whenever Galactus attacks, destroy target land.'"
        var chapter = Cards.Named("The Coming of Galactus").Abilities.OfType<MTGRulesIR.Model.ChapterAbility>().Single(x => x.Chapters.Contains(4));
        var create = Assert.IsType<MTGRulesIR.Model.CreateTokens>(chapter.Effect);
        var spec = Assert.IsType<MTGRulesIR.Model.TokenSpec>(create.Token);

        var game = Started();
        var galactus = game.CreateToken(spec, P0);
        Settle(game);
        var traits = Traits(game, galactus);
        Assert.Equal((16, 16), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Trample"));

        var land = Put(game, Cards.Basic("Plains"), 1);
        game.Emit(new AttackersDeclared(P0, [galactus]));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(land).Zone);
    }

    [Fact]
    public void JadeStatueIsACreatureUntilEndOfCombat()
    {
        // "{2}: This artifact becomes a 3/6 Golem artifact creature until end of combat. Activate only during combat."
        var game = Started();
        var statue = Put(game, Cards.Named("Jade Statue"), 0);
        Lands(game, "Forest", 2);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == statue);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Activate(game, statue);
        var traits = Traits(game, statue);
        Assert.True(traits.IsCreature);
        Assert.Equal((3, 6), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void VoidWinnowerKeepsEvenCreaturesFromBlocking()
    {
        // "Your opponents can't block with creatures with even mana values."
        var game = Started();
        Put(game, Cards.Named("Void Winnower"), 0);
        var even = Put(game, Bear(), 1);
        var odd = Put(game, Cub, 1);
        var mine = Put(game, Bear("My Bear"), 0);
        Assert.True(Traits(game, even).Cant("Block"));
        Assert.False(Traits(game, odd).Cant("Block"));
        Assert.False(Traits(game, mine).Cant("Block"));
    }

    [Fact]
    public void ObeliskOfUndoingReturnsOnlyWhatItsControllerOwnsAndControls()
    {
        // "{6}, {T}: Return target permanent you both own and control to your hand."
        var game = Started();
        var obelisk = Put(game, Cards.Named("Obelisk of Undoing"), 0);
        Lands(game, "Forest", 6);
        var theirs = Put(game, Cub, 1);
        var before = Hand(game, P0);
        Activate(game, obelisk);
        Assert.Equal(before + 1, Hand(game, P0));
        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void TelimTorsEdictExilesOnlyWhatItsCasterOwnsOrControls()
    {
        // "Exile target permanent you own or control."
        var game = Started();
        Lands(game, "Mountain", 1);
        var theirs = Put(game, Cub, 1);
        Cast(game, Cards.Named("Telim'Tor's Edict"));
        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile && x.Owner == P0);
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 18)]
    public void ArchangelOfWrathDealsDamageAgainWhenKickedTwice(bool both, int life)
    {
        // "When this creature enters, if it was kicked, it deals 2 damage to any target."
        // "When this creature enters, if it was kicked twice, it deals 2 damage to any target."
        var game = Started();
        Lands(game, "Plains", 4);
        Lands(game, "Swamp", 1);
        if (both)
            Lands(game, "Mountain", 1);
        Cast(game, Cards.Named("Archangel of Wrath"));
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 19)]
    public void GibberingDescentSkipsTheUpkeepOfAnEmptyHand(bool emptyHand, int life)
    {
        // "At the beginning of each player's upkeep, that player loses 1 life and discards a card."
        // "Hellbent — Skip your upkeep step if you have no cards in hand."
        var game = Fighting(attacks: false);
        Put(game, Cards.Named("Gibbering Descent"), 0);
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Graveyard, P0);
        if (!emptyHand)
        {
            Put(game, Cub, 0, Zone.Hand);
            Put(game, Cub, 0, Zone.Hand);
        }

        game.PlayTurn(P0);

        Assert.Equal(life, Life(game, P0));
    }

    [Fact]
    public void WatcherInTheWebBlocksEight()
    {
        // "This creature can block an additional seven creatures each combat."
        var game = Started();
        var watcher = Put(game, Cards.Named("Watcher in the Web"), 0);
        var bear = Put(game, Bear(), 0);
        Assert.Equal(7, Traits(game, watcher).ExtraBlocks);
        Assert.Equal(0, Traits(game, bear).ExtraBlocks);
        // "That creature can block up to two additional creatures this turn."
        Assert.Equal(2, Characteristics.AdditionalBlocks("UpToTwoAdditionalCreatures"));
        Assert.Equal(1, Characteristics.AdditionalBlocks("AnAdditionalCreature"));
    }

    [Fact]
    public void AliriosStaysTappedWhileItsControllerHasAReflection()
    {
        // "Alirios doesn't untap during your untap step if you control a Reflection."
        var game = Fighting(attacks: false);
        var alirios = Put(game, Cards.Named("Alirios, Enraptured"), 0);
        var bear = Put(game, Bear(), 0);
        Settle(game);
        Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
        game.Tap(alirios);
        game.Tap(bear);

        game.PlayTurn(P0);

        Assert.True(game.State.Object(alirios).Tapped);
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void AliriosUntapsWithoutAReflection()
    {
        var game = Fighting(attacks: false);
        var alirios = Put(game, Cards.Named("Alirios, Enraptured"), 0);
        Settle(game);
        foreach (var token in game.State.Battlefield.Where(x => x.IsToken).ToList())
            game.MoveToZone(token.Id, Zone.Graveyard, P0);
        Settle(game);
        game.Tap(alirios);

        game.PlayTurn(P0);

        Assert.False(game.State.Object(alirios).Tapped);
    }

    [Fact]
    public void CloudstoneCurioReturnsAPermanentSharingAType()
    {
        // "Whenever a nonartifact permanent you control enters, you may return another permanent you control that shares a permanent type with it to its owner's hand."
        var game = Started();
        Put(game, Cards.Named("Cloudstone Curio"), 0);
        Settle(game);
        var bear = Put(game, Bear(), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        var cub = Put(game, Cub, 0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
    }

    [Fact]
    public void WildPairFetchesACreatureWithTheSameTotal()
    {
        // "Whenever a creature enters, if you cast it from your hand, you may search your library for a creature card with the same total power and toughness, put it onto the battlefield, then shuffle."
        var game = Started();
        Put(game, Cards.Named("Wild Pair"), 0);
        Lands(game, "Forest", 2);
        var crab = Put(game, Cards.Vanilla("Crab", "{2}{U}", 1, 3), 0, Zone.Library);
        var wurm = Put(game, Cards.Vanilla("Wurm", "{4}{G}{G}", 6, 6), 0, Zone.Library);
        Cast(game, Bear());
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(crab).Zone);
        Assert.Equal(Zone.Library, game.State.Object(wurm).Zone);
    }

    [Fact]
    public void ChromeMoxMakesManaOfTheExiledCardsColors()
    {
        // "Imprint — When this artifact enters, you may exile a nonartifact, nonland card from your hand."
        // "{T}: Add one mana of any of the exiled card's colors."
        var game = Started();
        var goblin = Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0, Zone.Hand);
        var mox = Cast(game, Cards.Named("Chrome Mox"));
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(goblin).Zone);
        Assert.Equal([Color.Red], ManaPayment.Produces(game.State, game.State.Object(mox)).Select(x => x.Value));
        var raider = Cast(game, Cards.Vanilla("Raider", "{R}", 1, 1));
        Assert.Equal(Zone.Battlefield, game.State.Object(raider).Zone);
        Assert.True(game.State.Object(mox).Tapped);
    }

    [Fact]
    public void ChromeMoxWithNothingImprintedMakesNoMana()
    {
        var game = Started();
        var mox = Put(game, Cards.Named("Chrome Mox"), 0);
        Assert.Empty(ManaPayment.Produces(game.State, game.State.Object(mox)));
    }

    [Fact]
    public void CommandTowerMakesNoManaWithoutACommander()
    {
        // "{T}: Add one mana of any color in your commander's color identity." The engine has no commander.
        var game = Started();
        var tower = Put(game, Cards.Named("Command Tower"), 0);
        Assert.Empty(ManaPayment.Produces(game.State, game.State.Object(tower)));
        var bear = Put(game, Bear(), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
    }

    [Fact]
    public void FloodgateIsSacrificedWhenItHasFlying()
    {
        // "When this creature has flying, sacrifice it."
        var game = Started();
        var floodgate = Put(game, Cards.Named("Floodgate"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(floodgate).Zone);
        Lands(game, "Plains", 3);
        Cast(game, Cards.Named("Angelic Blessing"));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(floodgate).Zone);
    }

    [Theory]
    [InlineData("Mountain", 18, true)]
    [InlineData("Plains", 20, false)]
    public void ThornscapeBattlemageDoesWhatTheKickerPaidSays(string land, int life, bool artifactLeft)
    {
        // "Kicker {R} and/or {W}"
        // "When this creature enters, if it was kicked with its {R} kicker, it deals 2 damage to any target."
        // "When this creature enters, if it was kicked with its {W} kicker, destroy target artifact."
        var game = Started();
        Lands(game, "Forest", 3);
        Lands(game, land, 1);
        var statue = Put(game, Cards.Named("Jade Statue"), 1);
        Cast(game, Cards.Named("Thornscape Battlemage"));
        Settle(game);
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(artifactLeft, game.State.Object(statue).Zone == Zone.Battlefield);
    }

    [Fact]
    public void ThornscapeBattlemageKickedBothWaysDoesBoth()
    {
        var game = Started();
        Lands(game, "Forest", 3);
        Lands(game, "Mountain", 1);
        Lands(game, "Plains", 1);
        var statue = Put(game, Cards.Named("Jade Statue"), 1);
        Cast(game, Cards.Named("Thornscape Battlemage"));
        Settle(game);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Graveyard, game.State.Object(statue).Zone);
    }

    [Fact]
    public void UrborgLhurgoyfMillsForEachKickerPaid()
    {
        // "Kicker {U} and/or {B}"; "As this creature enters, mill three cards for each time it was kicked."
        var game = Started();
        Lands(game, "Forest", 2);
        Lands(game, "Island", 1);
        Lands(game, "Swamp", 1);
        var before = game.State.Player(P0).Graveyard.Count;
        Cast(game, Cards.Named("Urborg Lhurgoyf"));
        Settle(game);
        Assert.Equal(before + 6, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void WhichKickerNamesTheKickerOfEachCondition()
    {
        var self = new MTGRulesIR.Model.Self();
        MTGRulesIR.Model.Ability Line() => new MTGRulesIR.Model.SpellAbility(new MTGRulesIR.Model.Sequence(
        [
            new MTGRulesIR.Model.Conditional(new MTGRulesIR.Model.WasCastWith(self, "Kicked"), new MTGRulesIR.Model.Draw(null, new MTGRulesIR.Model.Fixed(1))),
            new MTGRulesIR.Model.Conditional(new MTGRulesIR.Model.WasCastWith(self, "Kicked"), new MTGRulesIR.Model.Draw(null, new MTGRulesIR.Model.Fixed(2))),
        ]));

        var restored = MTGRulesIR.Lowering.WhichKicker.Restore([Line()], "if this spell was kicked with its {2}{R} kicker, draw a card. if it was kicked with its {3}{U} kicker, draw two cards.");
        var steps = ((MTGRulesIR.Model.Sequence)((MTGRulesIR.Model.SpellAbility)restored[0]).Effect).Steps.Cast<MTGRulesIR.Model.Conditional>().Select(x => ((MTGRulesIR.Model.WasCastWith)x.If).How);
        Assert.Equal(["Kicker:{2}{r}", "Kicker:{3}{u}"], steps);

        // One kicker named for two conditions: left as it was.
        var kept = MTGRulesIR.Lowering.WhichKicker.Restore([Line()], "if this spell was kicked with its {2}{R} kicker, draw a card.");
        Assert.All(((MTGRulesIR.Model.Sequence)((MTGRulesIR.Model.SpellAbility)kept[0]).Effect).Steps.Cast<MTGRulesIR.Model.Conditional>(), x => Assert.Equal("Kicked", ((MTGRulesIR.Model.WasCastWith)x.If).How));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Alirios, Enraptured", "Arashin War Beast", "Arcane Signet", "Archangel of Wrath", "Briarbridge Patrol", "Chrome Mox", "Cloudstone Curio", "Command Tower", "Desert Nomads",
                     "Figure of Destiny", "Floodgate", "Foe-Razer Regent", "Frenzied Raider", "Gibbering Descent", "Guardian of New Benalia", "Jade Statue", "Jolly Gerbils", "Obelisk of Undoing",
                     "Pit of Offerings", "Psychogenic Probe", "Renegade Krasis", "Savior of Ollenbock", "Student of Elements // Tobita, Master of Winds", "Sylvan Echoes", "Telim'Tor's Edict",
                     "The Coming of Galactus", "Void Winnower", "Voldaren Bloodcaster // Bloodbat Summoner", "Watcher in the Web", "Wild Pair", "Yare",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
