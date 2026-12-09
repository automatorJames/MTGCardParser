namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-five: the Case cards ("to solve — …" at the beginning of the end step, "solved —
/// …" once it has been), a duration or condition said before the steps it covers, several tokens made by one sentence,
/// a life total that is exactly a number, cards of a kind in a zone, blockers beyond the first, a second target with
/// the first's controller, one of several numbers, a cost that is less during a turn or step, and an Aura named for
/// the keyword it gives.
/// </summary>
public sealed class EngineRoundOneHundredThirtyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    /// <summary>An ability of a permanent, activated and resolved.</summary>
    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static bool Offered(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone ZoneOf(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int InZone(Game game, PlayerId player, Zone zone) => game.State.Objects.Values.Count(x => x.Zone == zone && x.Owner == player);

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static IEnumerable<GameObject> Tokens(Game game, string name) => game.State.Battlefield.Where(x => x.IsToken && x.Card.Name == name);

    /// <summary>The first player's end step begins, and what triggers there resolves.</summary>
    static void EndStep(Game game)
    {
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
    }

    static bool Solved(Game game, ObjectId id) => Filters.Designated(game.State, game.State.Object(id), "Solved");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CaseOfTheGatewayExpressIsSolvedWhenThreeCreaturesAttacked(bool attacked)
    {
        // "To solve — Three or more creatures attacked this turn." "Solved — Creatures you control get +1/+0."
        var game = Started();
        var express = Put(game, Cards.Named("Case of the Gateway Express"), 0);
        var cubs = Enumerable.Range(0, 3).Select(_ => Put(game, Cub, 0)).ToList();
        Settle(game);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [.. cubs]));
        Assert.Equal(1, Traits(game, cubs[0]).Power);
        EndStep(game);
        Assert.Equal(attacked, Solved(game, express));
        Assert.Equal(attacked ? 2 : 1, Traits(game, cubs[0]).Power);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public void CaseOfTheFilchedFalconMakesABirdOfAnArtifactOnceSolved(int clues)
    {
        // "When this Case enters, investigate." "To solve — You control three or more artifacts."
        // "Solved — {2}{U}, Sacrifice this Case: Put four +1/+1 counters on target noncreature artifact. It becomes a 0/0 Bird creature with flying in addition to its other types."
        var game = Started();
        Lands(game, "Island", 3);
        var falcon = Put(game, Cards.Named("Case of the Filched Falcon"), 0);
        Settle(game);
        Assert.Single(Tokens(game, "Clue"));
        for (var i = 1; i < clues; i++)
            game.CreateToken(new TokenSpec(Predefined: "Clue"), P0);
        Assert.False(Offered(game, falcon));
        EndStep(game);
        Assert.Equal(clues >= 3, Solved(game, falcon));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(clues >= 3, Offered(game, falcon));
        if (clues < 3)
            return;
        Activate(game, falcon);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, falcon));
        var bird = Assert.Single(Tokens(game, "Clue"), x => x.CountersOf("+1/+1") == 4);
        var traits = Traits(game, bird.Id);
        Assert.True(traits.IsCreature);
        Assert.Contains("Bird", traits.Subtypes);
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying"));
    }

    [Fact]
    public void CaseOfTheCrimsonPulseRefillsTheHandEachUpkeepOnceSolved()
    {
        // "When this Case enters, discard a card, then draw two cards." "To solve — You have no cards in hand."
        // "Solved — At the beginning of your upkeep, discard your hand, then draw two cards."
        var game = Started();
        var pulse = Put(game, Cards.Named("Case of the Crimson Pulse"), 0);
        Settle(game);
        Assert.Equal(2, InZone(game, P0, Zone.Hand));
        EndStep(game);
        Assert.False(Solved(game, pulse));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(2, InZone(game, P0, Zone.Hand));
        Assert.Equal(0, InZone(game, P0, Zone.Graveyard));
        foreach (var card in game.State.Objects.Values.Where(x => x.Zone == Zone.Hand && x.Owner == P0).ToList())
            game.MoveToZone(card.Id, Zone.Graveyard);
        EndStep(game);
        Assert.True(Solved(game, pulse));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(2, InZone(game, P0, Zone.Hand));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(2, InZone(game, P0, Zone.Hand));
        Assert.Equal(4, InZone(game, P0, Zone.Graveyard));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    public void CaseOfTheUneatenFeastIsSolvedByFiveLifeGainedInATurn(int creatures)
    {
        // "Whenever a creature you control enters, you gain 1 life." "To solve — You've gained 5 or more life this turn."
        var game = Started();
        var feast = Put(game, Cards.Named("Case of the Uneaten Feast"), 0);
        for (var i = 0; i < creatures; i++)
        {
            Put(game, Cub, 0);
            Settle(game);
        }
        Assert.Equal(20 + creatures, game.State.Player(P0).Life);
        Assert.False(Offered(game, feast));
        EndStep(game);
        Assert.Equal(creatures >= 5, Solved(game, feast));
        Assert.Equal(creatures >= 5, Offered(game, feast));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public void CaseOfTheGorgonsKissBecomesAGorgonOnceThreeCreatureCardsReachedGraveyards(int cards)
    {
        // "To solve — Three or more creature cards were put into graveyards from anywhere this turn."
        // "Solved — This Case is a 4/4 Gorgon creature with deathtouch and lifelink in addition to its other types."
        var game = Started();
        var kiss = Put(game, Cards.Named("Case of the Gorgon's Kiss"), 0);
        Settle(game);
        for (var i = 0; i < cards; i++)
            game.MoveToZone(Put(game, Cub, i % 2, Zone.Hand), Zone.Graveyard);
        game.MoveToZone(Put(game, Cards.Basic("Forest"), 0, Zone.Hand), Zone.Graveyard);
        Assert.False(Traits(game, kiss).IsCreature);
        EndStep(game);
        var traits = Traits(game, kiss);
        Assert.Equal(cards >= 3, Solved(game, kiss));
        Assert.Equal(cards >= 3, traits.IsCreature);
        if (cards < 3)
            return;
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.Contains("Gorgon", traits.Subtypes);
        Assert.True(traits.HasKeyword("Deathtouch"));
        Assert.True(traits.HasKeyword("Lifelink"));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public void CaseOfTheTrampledGardenIsSolvedByTotalPowerEight(int power, bool solved)
    {
        // "When this Case enters, distribute two +1/+1 counters among one or two target creatures you control."
        // "To solve — Creatures you control have total power 8 or greater."
        var game = Started();
        Put(game, Cards.Vanilla("Beast", "{3}{G}", power, 4), 0);
        Put(game, Ox, 0);
        var garden = Put(game, Cards.Named("Case of the Trampled Garden"), 0);
        Settle(game);
        Assert.Equal(power + 2 + 2, game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsCreature).Sum(x => Traits(game, x.Id).Power));
        EndStep(game);
        Assert.Equal(solved, Solved(game, garden));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CaseOfTheBurningMasksCountsTheSourcesThatDealtDamage(bool three)
    {
        // "When this Case enters, it deals 3 damage to target creature an opponent controls."
        // "To solve — Three or more sources you controlled dealt damage this turn."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var first = Put(game, Cub, 0);
        var second = Put(game, Cub, 0);
        var masks = Put(game, Cards.Named("Case of the Burning Masks"), 0);
        Settle(game);
        Assert.Equal(3, game.State.Object(ox).Damage);
        game.DealDamage(first, TargetRef.Of(P1), 1, false);
        game.DealDamage(three ? second : first, TargetRef.Of(P1), 1, false);
        EndStep(game);
        Assert.Equal(three, Solved(game, masks));
    }

    [Fact]
    public void CaseOfTheStashedSkeletonIsSolvedOnceItsSkeletonIsGone()
    {
        // "When this Case enters, create a 2/1 black Skeleton creature token and suspect it." "To solve — You control no suspected Skeletons."
        var game = Started();
        var stash = Put(game, Cards.Named("Case of the Stashed Skeleton"), 0);
        Settle(game);
        var skeleton = Assert.Single(Tokens(game, "Skeleton"));
        Assert.True(Filters.Designated(game.State, skeleton, "Suspected"));
        EndStep(game);
        Assert.False(Solved(game, stash));
        game.MoveToZone(skeleton.Id, Zone.Graveyard);
        EndStep(game);
        Assert.True(Solved(game, stash));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public void CaseOfThePilferedProofAddsAClueToTokensOnceSolved(int detectives)
    {
        // "To solve — You control three or more Detectives."
        // "Solved — If one or more tokens would be created under your control, those tokens plus a Clue token are created instead."
        var game = Started();
        Lands(game, "Plains", 2);
        var proof = Put(game, Cards.Named("Case of the Pilfered Proof"), 0);
        for (var i = 0; i < detectives; i++)
            Put(game, Cards.Vanilla("Sleuth", "{1}{W}", 2, 2, "Detective"), 0);
        Settle(game);
        EndStep(game);
        Assert.Equal(detectives >= 3, Solved(game, proof));
        game.Emit(new StepBegan(Step.Main1, P0));
        // "Create two 1/1 white Soldier creature tokens."
        Cast(game, Cards.Named("Raise the Alarm"));
        Assert.Equal(2, Tokens(game, "Soldier").Count());
        Assert.Equal(detectives >= 3 ? 1 : 0, Tokens(game, "Clue").Count());
    }

    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    public void CaseOfTheShatteredPactIsSolvedByFiveColors(int colors)
    {
        // "To solve — There are five colors among permanents you control."
        // "Solved — At the beginning of combat on your turn, target creature you control gains flying, double strike, and vigilance until end of turn."
        var game = Started();
        var pact = Put(game, Cards.Named("Case of the Shattered Pact"), 0);
        var creatures = new[] { "{W}", "{U}", "{B}", "{R}", "{G}" }.Take(colors).Select(cost => Put(game, Cards.Vanilla("Scout", cost, 1, 1), 0)).ToList();
        Settle(game);
        EndStep(game);
        Assert.Equal(colors == 5, Solved(game, pact));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(colors == 5, creatures.Any(x => Traits(game, x).HasKeyword("Flying") && Traits(game, x).HasKeyword("DoubleStrike") && Traits(game, x).HasKeyword("Vigilance")));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void NearDeathExperienceWinsAtExactlyOneLife(int life, bool wins)
    {
        // "At the beginning of your upkeep, if you have exactly 1 life, you win the game."
        var game = Started();
        Put(game, Cards.Named("Near-Death Experience"), 0);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(wins ? P0 : (PlayerId?)null, game.State.Winner);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(19, false)]
    public void MortalCombatWinsWithTwentyCreatureCardsInTheGraveyard(int cards, bool wins)
    {
        // "At the beginning of your upkeep, if twenty or more creature cards are in your graveyard, you win the game."
        var game = Started();
        Put(game, Cards.Named("Mortal Combat"), 0);
        for (var i = 0; i < cards; i++)
            Put(game, Cub, 0, Zone.Graveyard);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(wins ? P0 : (PlayerId?)null, game.State.Winner);
    }

    [Theory]
    [InlineData(1, 6, 6)]
    [InlineData(3, 2, 4)]
    public void JohtullWurmShrinksForEachBlockerBeyondTheFirst(int blockers, int power, int toughness)
    {
        // "Whenever this creature becomes blocked, it gets -2/-1 until end of turn for each creature blocking it beyond the first."
        var game = Started();
        var wurm = Put(game, Cards.Named("Johtull Wurm"), 0);
        var blocking = Enumerable.Range(0, blockers).Select(_ => Put(game, Cub, 1)).ToList();
        game.Emit(new AttackersDeclared(P0, [wurm]));
        game.Emit(new BlockersDeclared(P1, [.. blocking.Select(x => (x, wurm))]));
        Settle(game);
        var traits = Traits(game, wurm);
        Assert.Equal((power, toughness), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void BioshiftMovesCountersBetweenCreaturesOfOneController()
    {
        // "Move any number of +1/+1 counters from target creature onto another target creature with the same controller."
        var game = Started();
        Lands(game, "Forest", 1);
        var theirs = Put(game, Ox, 1);
        game.Emit(new CountersChanged(theirs, "+1/+1", 3));
        var ox = Put(game, Ox, 0);
        game.Emit(new CountersChanged(ox, "+1/+1", 2));
        var cub = Put(game, Cub, 0);
        Cast(game, Cards.Named("Bioshift"));
        Assert.Equal(3, game.State.Object(theirs).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(ox).CountersOf("+1/+1"));
        Assert.Equal(2, game.State.Object(cub).CountersOf("+1/+1"));
    }

    [Fact]
    public void BestialMenaceMakesASnakeAWolfAndAnElephant()
    {
        // "Create a 1/1 green Snake creature token, a 2/2 green Wolf creature token, and a 3/3 green Elephant creature token."
        var game = Started();
        Lands(game, "Forest", 5);
        Cast(game, Cards.Named("Bestial Menace"));
        Assert.Equal(1, Traits(game, Assert.Single(Tokens(game, "Snake")).Id).Power);
        Assert.Equal(2, Traits(game, Assert.Single(Tokens(game, "Wolf")).Id).Power);
        Assert.Equal(3, Traits(game, Assert.Single(Tokens(game, "Elephant")).Id).Power);
    }

    [Fact]
    public void TrostanisSummonerBringsAKnightACentaurAndARhino()
    {
        // "When this creature enters, create a 2/2 white Knight creature token with vigilance, a 3/3 green Centaur creature token, and a 4/4 green Rhino creature token with trample."
        var game = Started();
        Put(game, Cards.Named("Trostani's Summoner"), 0);
        Settle(game);
        Assert.True(Traits(game, Assert.Single(Tokens(game, "Knight")).Id).HasKeyword("Vigilance"));
        Assert.Equal(3, Traits(game, Assert.Single(Tokens(game, "Centaur")).Id).Power);
        Assert.True(Traits(game, Assert.Single(Tokens(game, "Rhino")).Id).HasKeyword("Trample"));
    }

    [Fact]
    public void CarbonizeExilesTheCreatureItKills()
    {
        // "Carbonize deals 3 damage to any target. If it's a creature, it can't be regenerated this turn, and if it would die this turn, exile it instead."
        var game = Started();
        Lands(game, "Mountain", 3);
        var ox = Put(game, Cards.Vanilla("Calf", "{1}{W}", 2, 3), 1);
        Cast(game, Cards.Named("Carbonize"));
        Assert.Equal(Zone.Exile, ZoneOf(game, ox));
    }

    [Fact]
    public void CarbonizeAtAPlayerIsThreeDamage()
    {
        var game = Started();
        Lands(game, "Mountain", 3);
        Cast(game, Cards.Named("Carbonize"));
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void AshlingThePilgrimBurnsEverythingTheThirdTime()
    {
        // "{1}{R}: Put a +1/+1 counter on Ashling. If this is the third time this ability has resolved this turn, remove all +1/+1 counters from Ashling, and it deals that much damage to each creature and each player."
        var game = Started();
        Lands(game, "Mountain", 6);
        var ashling = Put(game, Cards.Named("Ashling the Pilgrim"), 0);
        var ox = Put(game, Ox, 1);
        Activate(game, ashling);
        Activate(game, ashling);
        Assert.Equal(2, game.State.Object(ashling).CountersOf("+1/+1"));
        Assert.Equal(20, game.State.Player(P1).Life);
        Activate(game, ashling);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.Equal(3, game.State.Object(ox).Damage);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, ashling));
    }

    [Fact]
    public void RevengeOfTheHuntedPumpsUntilEndOfTurn()
    {
        // "Until end of turn, target creature gets +6/+6 and gains trample, and all creatures able to block it this turn do so."
        var game = Started();
        Lands(game, "Forest", 6);
        var cub = Put(game, Cub, 0);
        Cast(game, Cards.Named("Revenge of the Hunted"));
        var traits = Traits(game, cub);
        Assert.Equal((7, 7), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Trample"));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Equal(1, Traits(game, cub).Power);
        Assert.False(Traits(game, cub).HasKeyword("Trample"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingStatementCostsTwoLessDuringYourEndStep(bool endStep)
    {
        // "This spell costs {2} less to cast during your end step."
        var game = Started();
        Lands(game, "Plains", 2);
        Lands(game, "Swamp", 1);
        Put(game, Ox, 1);
        var statement = Put(game, Cards.Named("Closing Statement"), 0, Zone.Hand);
        if (endStep)
            game.Emit(new StepBegan(Step.End, P0));
        Assert.Equal(endStep, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == statement));
    }

    [Fact]
    public void HyldasCrownOfWinterTapsForNothingDuringYourTurn()
    {
        // "{1}, {T}: Tap target creature. This ability costs {1} less to activate during your turn."
        var game = Started();
        var crown = Put(game, Cards.Named("Hylda's Crown of Winter"), 0);
        var ox = Put(game, Ox, 1);
        Activate(game, crown);
        Assert.True(game.State.Object(ox).Tapped);
    }

    [Fact]
    public void TransitMageFindsAnArtifactOfManaValueFourOrFive()
    {
        // "When this creature enters, you may search your library for an artifact card with mana value 4 or 5, reveal it, put it into your hand, then shuffle."
        var game = Started();
        var three = Put(game, Cards.Vanilla("Cog", "{3}", 1, 1) with { Types = ["Artifact", "Creature"] }, 0, Zone.Library);
        var five = Put(game, Cards.Vanilla("Engine", "{5}", 4, 4) with { Types = ["Artifact", "Creature"] }, 0, Zone.Library);
        var six = Put(game, Cards.Vanilla("Colossus", "{6}", 6, 6) with { Types = ["Artifact", "Creature"] }, 0, Zone.Library);
        Put(game, Cards.Named("Transit Mage"), 0);
        Settle(game);
        Assert.Equal(Zone.Hand, ZoneOf(game, five));
        Assert.Equal(Zone.Library, ZoneOf(game, three));
        Assert.Equal(Zone.Library, ZoneOf(game, six));
    }

    [Theory]
    [InlineData(4, 16)]
    [InlineData(6, 16)]
    [InlineData(3, 20)]
    public void SarkhansUnsealingAnswersACreatureSpellOfPowerFourFiveOrSix(int power, int life)
    {
        // "Whenever you cast a creature spell with power 4, 5, or 6, this enchantment deals 4 damage to any target."
        var game = Started();
        Lands(game, "Forest", 2);
        Put(game, Cards.Named("Sarkhan's Unsealing"), 0);
        Cast(game, Cards.Vanilla("Beast", "{1}{G}", power, power));
        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Fact]
    public void TheAuraNamedLifelinkGivesLifelink()
    {
        // "Enchanted creature has lifelink."
        var game = Started();
        var cub = Put(game, Cub, 0);
        var aura = Put(game, Cards.Named("Lifelink"), 0);
        game.Emit(new Attached(aura, cub));
        Assert.True(Traits(game, cub).HasKeyword("Lifelink"));
        var other = Put(game, Cub, 0);
        Assert.False(Traits(game, other).HasKeyword("Lifelink"));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void SidequestCardCollectionTransformsWithEightCardsInTheGraveyard(int cards, bool transforms)
    {
        // "At the beginning of your end step, if eight or more cards are in your graveyard, transform this enchantment."
        var game = Started();
        var quest = Put(game, Cards.Named("Sidequest: Card Collection // Magicked Card"), 0);
        Settle(game);
        foreach (var card in game.State.Objects.Values.Where(x => x.Owner == P0 && x.Zone is Zone.Hand or Zone.Graveyard).ToList())
            game.MoveToZone(card.Id, Zone.Exile);
        for (var i = 0; i < cards; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        EndStep(game);
        Assert.Equal(transforms, game.State.Object(quest).Transformed);
    }

    [Fact]
    public void TheBelligerentOpensTheTopOfTheLibraryForTheTurn()
    {
        // "Whenever The Belligerent attacks, create a Treasure token. Until end of turn, you may look at the top card of your library any time, and you may play lands and cast spells from the top of your library."
        var game = Started();
        var ship = Put(game, Cards.Named("The Belligerent"), 0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => ZoneOf(game, x.Card) == Zone.Library);
        game.Emit(new AttackersDeclared(P0, [ship]));
        Settle(game);
        Assert.Single(Tokens(game, "Treasure"));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => ZoneOf(game, x.Card) == Zone.Library);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => ZoneOf(game, x.Card) == Zone.Library);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void FormidableAddsUpThePowerOfYourCreatures(int oxen, bool offered)
    {
        // "Formidable — {3}{R}{R}: Creatures you control gain menace until end of turn. Activate only if creatures you control have total power 8 or greater."
        var game = Started();
        Lands(game, "Mountain", 5);
        var pummeler = Put(game, Cards.Named("Atarka Pummeler"), 0);
        for (var i = 0; i < oxen; i++)
            Put(game, Ox, 0);
        Assert.Equal(offered, Offered(game, pummeler));
    }

    [Fact]
    public void AgrusKosSuspectsTheCreatureChosenThenExilesIt()
    {
        // "Whenever Agrus Kos enters or attacks, choose up to one target creature. If it's suspected, exile it. Otherwise, suspect it."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var agrus = Put(game, Cards.Named("Agrus Kos, Spirit of Justice"), 0);
        Settle(game);
        Assert.True(Filters.Designated(game.State, game.State.Object(ox), "Suspected"));
        Assert.False(Filters.Designated(game.State, game.State.Object(agrus), "Suspected"));
        game.Emit(new AttackersDeclared(P0, [agrus]));
        Settle(game);
        Assert.Equal(Zone.Exile, ZoneOf(game, ox));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, agrus));
    }

    [Fact]
    public void PhyrexianScripturesMakesAnArtifactOfTheCreatureItGrows()
    {
        // "I — Put a +1/+1 counter on up to one target creature. That creature becomes an artifact in addition to its other types."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var scriptures = Put(game, Cards.Named("Phyrexian Scriptures"), 0);
        Settle(game);
        Assert.Equal(1, game.State.Object(ox).CountersOf("+1/+1"));
        Assert.Contains("Artifact", Traits(game, ox).Types);
        Assert.True(Traits(game, ox).IsCreature);
        Assert.DoesNotContain("Artifact", Traits(game, scriptures).Types);
    }

    [Fact]
    public void RoaringEarthMakesASpiritOfALand()
    {
        // "Channel — {X}{G}{G}, Discard this card: Put X +1/+1 counters on target land you control. It becomes a 0/0 green Spirit creature with haste. It's still a land."
        var game = Started();
        Lands(game, "Forest", 4);
        var earth = Put(game, Cards.Named("Roaring Earth"), 0, Zone.Hand);
        Activate(game, earth);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, earth));
        var spirit = Assert.Single(game.State.Battlefield, x => x.CountersOf("+1/+1") > 0);
        var traits = Traits(game, spirit.Id);
        Assert.Equal(2, spirit.CountersOf("+1/+1"));
        Assert.True(traits.IsCreature);
        Assert.Contains("Land", traits.Types);
        Assert.Contains("Spirit", traits.Subtypes);
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Haste"));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id != spirit.Id && Traits(game, x.Id).IsCreature);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmperorCrocodileIsSacrificedOnlyWhenItIsAlone(bool alone)
    {
        // "When you control no other creatures, sacrifice this creature."
        var game = Started();
        if (!alone)
            Put(game, Cub, 0);
        Put(game, Ox, 1);
        var crocodile = Put(game, Cards.Named("Emperor Crocodile"), 0);
        Settle(game);
        Assert.Equal(alone ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, crocodile));
    }

    [Fact]
    public void ArlinnsCreaturesEnterWithACounterUntilYourNextTurn()
    {
        // "+1: Until your next turn, you may cast creature spells as though they had flash, and each creature you control enters with an additional +1/+1 counter on it."
        var game = Started();
        Lands(game, "Forest", 2);
        var arlinn = Put(game, Cards.Named("Arlinn, the Pack's Hope // Arlinn, the Moon's Fury"), 0);
        var before = Cast(game, Cub);
        Assert.Equal(0, game.State.Object(before).CountersOf("+1/+1"));
        Activate(game, arlinn);
        var after = Cast(game, Cub);
        Assert.Equal(1, game.State.Object(after).CountersOf("+1/+1"));
        var theirs = Put(game, Cub, 1);
        Assert.Equal(0, game.State.Object(theirs).CountersOf("+1/+1"));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        var later = Put(game, Cub, 0);
        Assert.Equal(1, game.State.Object(later).CountersOf("+1/+1"));
        // "Until your next turn": it ends as that turn begins (round 263; it had been held through the turn after this).
        game.Emit(new TemporaryEffectsExpired(game.State.Turn + 1));
        game.Emit(new TurnBegan(game.State.Turn + 2, P0));
        var last = Put(game, Cub, 0);
        Assert.Equal(0, game.State.Object(last).CountersOf("+1/+1"));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Case of the Gateway Express", "Case of the Filched Falcon", "Case of the Crimson Pulse", "Case of the Uneaten Feast", "Case of the Gorgon's Kiss", "Case of the Trampled Garden",
                     "Case of the Burning Masks", "Case of the Stashed Skeleton", "Case of the Pilfered Proof", "Case of the Shattered Pact", "Case of the Ransacked Lab", "Near-Death Experience",
                     "Mortal Combat", "Johtull Wurm", "Jungle Wurm", "Bioshift", "Simic Guildmage", "Bestial Menace", "Trostani's Summoner", "Mascot Exhibition", "Carbonize", "Disintegrate",
                     "Ashling the Pilgrim", "Revenge of the Hunted", "Closing Statement", "Mental Modulation", "Hylda's Crown of Winter", "Transit Mage", "Sarkhan's Unsealing", "Founding the Third Path",
                     "Lifelink", "Vigilance", "Sidequest: Card Collection // Magicked Card", "The Belligerent", "Atarka Pummeler", "Agrus Kos, Spirit of Justice", "Phyrexian Scriptures",
                     "Roaring Earth", "Rootwise Survivor", "Mimic Vat", "Emperor Crocodile", "Arlinn, the Pack's Hope // Arlinn, the Moon's Fury",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
