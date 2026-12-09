using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-four: "permanents enter tapped this turn" from a spell; conditions on what happened
/// this turn (attacked or blocked, counters put by you, creatures that crewed a vehicle); triggers on a player or
/// permanent targeted by an ability and on a permanent taken from you; an optional additional cost that was paid; a
/// process the opponent may repeat; "as this creature enters or is turned face up"; vanishing with no number; and
/// choices of an opponent, a permanent type and two kinds of card name.
/// </summary>
public sealed class EngineRoundOneHundredFortyFourTests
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
    public void DueRespectHasPermanentsEnterTappedThisTurn()
    {
        // "Permanents enter tapped this turn."
        var game = Started();
        Lands(game, "Plains", 2);
        var before = Put(game, Bear(), 0);
        Assert.False(game.State.Object(before).Tapped);
        Cast(game, Cards.Named("Due Respect"));
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        Assert.True(game.State.Object(mine).Tapped);
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.False(game.State.Object(before).Tapped);
    }

    [Fact]
    public void NahirisLithoformingGivesLandPlaysAndHasLandsEnterTapped()
    {
        // "Sacrifice X lands. For each land sacrificed this way, draw a card. You may play X additional lands this turn. Lands you control enter tapped this turn."
        var game = Started();
        Lands(game, "Mountain", 4);
        var hand = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Hand)).ToList();
        Cast(game, Cards.Named("Nahiri's Lithoforming"));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
        foreach (var land in hand)
        {
            game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
            Assert.True(game.State.Object(land).Tapped);
        }
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand);
        // A creature isn't a land you control: it enters untapped.
        var bear = Put(game, Bear(), 0);
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void GideonsTriumphTakesACreatureThatAttackedOrBlocked()
    {
        // "Target opponent sacrifices a creature of their choice that attacked or blocked this turn."
        var game = Started();
        Lands(game, "Plains", 2);
        var idle = Put(game, Bear("Idle"), 1);
        var attacker = Put(game, Bear("Attacker"), 1);
        game.Emit(new AttackersDeclared(P1, [attacker]));
        Cast(game, Cards.Named("Gideon's Triumph"));
        Assert.Equal(Zone.Graveyard, game.State.Object(attacker).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(idle).Zone);
    }

    [Fact]
    public void GideonsTriumphTakesNothingWhenNoCreatureFought()
    {
        var game = Started();
        Lands(game, "Plains", 2);
        var idle = Put(game, Bear("Idle"), 1);
        Cast(game, Cards.Named("Gideon's Triumph"));
        Assert.Equal(Zone.Battlefield, game.State.Object(idle).Zone);
    }

    [Fact]
    public void SigardianPaladinHasItsKeywordsOnceItsControllerPutACounter()
    {
        // "As long as you've put one or more +1/+1 counters on a creature this turn, this creature has trample and lifelink."
        var game = Started();
        var paladin = Put(game, Cards.Named("Sigardian Paladin"), 0);
        var bear = Put(game, Bear(), 0);
        Assert.False(Traits(game, paladin).HasKeyword("Trample"));
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P1));
        Assert.False(Traits(game, paladin).HasKeyword("Trample"));
        game.Emit(new CountersChanged(bear, "charge", 1, P0));
        Assert.False(Traits(game, paladin).HasKeyword("Trample"));
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));
        Assert.True(Traits(game, paladin).HasKeyword("Trample"));
        Assert.True(Traits(game, paladin).HasKeyword("Lifelink"));
    }

    [Fact]
    public void LuxuriousLocomotiveMakesATreasureForEachCreatureThatCrewedIt()
    {
        // "Whenever this Vehicle attacks, create a Treasure token for each creature that crewed it this turn."
        var game = Started();
        var locomotive = Put(game, Cards.Named("Luxurious Locomotive"), 0);
        Put(game, Bear(), 0);
        Put(game, Bear("Other Bear"), 0);
        Activate(game, locomotive);
        var crew = game.Log.OfType<Crewed>().Count();
        Assert.InRange(crew, 1, 2);
        game.Emit(new AttackersDeclared(P0, [locomotive]));
        Settle(game);
        Assert.Equal(crew, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void BurningCuriosityExilesThreeWhenItsAdditionalCostWasPaid(bool blighted, int exiled)
    {
        // "As an additional cost to cast this spell, you may blight 1."
        // "Exile the top two cards of your library. If this spell's additional cost was paid, exile the top three cards instead."
        var game = Started();
        Lands(game, "Mountain", 3);
        if (blighted)
            Put(game, Ox, 0);
        Cast(game, Cards.Named("Burning Curiosity"));
        Assert.Equal(exiled, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Owner == P0));
        Assert.Equal(blighted, game.State.Battlefield.Any(x => x.CountersOf("-1/-1") == 1));
    }

    [Fact]
    public void CrowdControlWardenEntersWithACounterForEachOtherCreature()
    {
        // "As this creature enters or is turned face up, put X +1/+1 counters on it, where X is the number of other creatures you control."
        var game = Started();
        Put(game, Bear(), 0);
        Put(game, Bear("Other Bear"), 0);
        Put(game, Bear("Theirs"), 1);
        var warden = Put(game, Cards.Named("Crowd-Control Warden"), 0);
        Settle(game);
        Assert.Equal(2, game.State.Object(warden).CountersOf("+1/+1"));
    }

    [Fact]
    public void ZidaneMakesATreasureWhenAnOpponentTakesAPermanent()
    {
        // "Whenever an opponent gains control of a permanent from you, you create a Treasure token."
        var game = Started();
        Put(game, Cards.Named("Zidane, Tantalus Thief"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        Settle(game);
        var tokens = game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0);
        // A permanent you take isn't one taken from you.
        game.Emit(new ControlChanged(theirs, P0));
        Settle(game);
        Assert.Equal(tokens, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
        game.Emit(new ControlChanged(bear, P1));
        Settle(game);
        Assert.Equal(tokens + 1, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
    }

    [Fact]
    public void LokiDrawsOnceATurnWhenAnAbilityOfYoursTargets()
    {
        // "Whenever a player or permanent becomes the target of an ability you control, draw a card. This ability triggers only once each turn."
        var game = Started();
        Put(game, Cards.Named("Loki, God of Mischief"), 0);
        var paladin = Put(game, Cards.Named("Sigardian Paladin"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Lands(game, "Forest", 3);
        Lands(game, "Plains", 3);
        Settle(game);
        var before = Hand(game, P0);
        Activate(game, paladin);
        Settle(game);
        Assert.Equal(before + 1, Hand(game, P0));
        Activate(game, paladin);
        Settle(game);
        Assert.Equal(before + 1, Hand(game, P0));
    }

    [Fact]
    public void LokiDoesntDrawForASpell()
    {
        var game = Started();
        Put(game, Cards.Named("Loki, God of Mischief"), 0);
        Put(game, Cub, 1);
        Lands(game, "Mountain", 2);
        Settle(game);
        var before = Hand(game, P0);
        Cast(game, Cards.Named("Lash Out"));
        Settle(game);
        Assert.Equal(before, Hand(game, P0));
    }

    [Fact]
    public void TradeSecretsIsRepeatedOnlyIfTheOpponentChooses()
    {
        // "Target opponent draws two cards, then you draw up to four cards. That opponent may repeat this process as many times as they choose."
        var game = Started();
        Lands(game, "Island", 3);
        var mine = Hand(game, P0);
        var theirs = Hand(game, P1);
        Cast(game, Cards.Named("Trade Secrets"));
        Assert.Equal(theirs + 2, Hand(game, P1));
        Assert.Equal(mine + 4, Hand(game, P0));
    }

    [Fact]
    public void GoblinFestivalGoesToAnOpponentWhenTheFlipIsLost()
    {
        // "{2}: This enchantment deals 1 damage to any target. Flip a coin. If you lose the flip, choose one of your opponents. That player gains control of this enchantment."
        var game = Started();
        var festival = Put(game, Cards.Named("Goblin Festival"), 0);
        Lands(game, "Mountain", 40);
        // Twenty flips at most: one of them is lost.
        for (var i = 0; i < 20 && game.State.Object(festival).Controller == P0; i++)
            Activate(game, festival);
        Assert.Equal(P1, game.State.Object(festival).Controller);
    }

    [Fact]
    public void TidewalkerVanishesAsItsTimeCountersRunOut()
    {
        // "This creature enters with a time counter on it for each Island you control." "Vanishing"
        var game = Started();
        Lands(game, "Island", 2);
        var tidewalker = Put(game, Cards.Named("Tidewalker"), 0);
        Settle(game);
        Assert.Equal(2, game.State.Object(tidewalker).CountersOf("time"));
        Assert.Equal(2, Traits(game, tidewalker).Power);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(1, game.State.Object(tidewalker).CountersOf("time"));
        Assert.Equal(Zone.Battlefield, game.State.Object(tidewalker).Zone);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(tidewalker).Zone);
    }

    [Fact]
    public void CouncilOfTheAbsoluteNamesANoncreatureNonlandCard()
    {
        // "As this creature enters, choose a noncreature, nonland card name."
        // The names offered are of cards the chooser can see: these are in the opponent's graveyard, not their hand.
        var game = Started();
        Put(game, Bear("Their Bear"), 1, Zone.Graveyard);
        Put(game, Cards.Named("Lash Out"), 1, Zone.Graveyard);
        var council = Put(game, Cards.Named("Council of the Absolute"), 0);
        Settle(game);
        Assert.Equal("Lash Out", game.State.Object(council).Chosen("CardName"));
    }

    [Fact]
    public void NecromentiaExilesTheNamedCardFromHandAndLibrary()
    {
        // "Choose a card name other than a basic land card name. Search target opponent's graveyard, hand, and library for any number of cards with that name and exile them."
        var game = Started();
        Lands(game, "Swamp", 3);
        // The name is one the chooser can see: a Cub in the opponent's graveyard (exiled with the rest).
        var seen = Put(game, Cub, 1, Zone.Graveyard);
        var inHand = Put(game, Cub, 1, Zone.Hand);
        var inLibrary = Put(game, Cub, 1, Zone.Library);
        Cast(game, Cards.Named("Necromentia"));
        Assert.Equal(Zone.Exile, game.State.Object(seen).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(inHand).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(inLibrary).Zone);
    }

    [Fact]
    public void CreepingRenaissanceReturnsTheCardsOfTheChosenPermanentType()
    {
        // "Choose a permanent type. Return all cards of the chosen type from your graveyard to your hand."
        var game = Started();
        Lands(game, "Forest", 5);
        var statue = Put(game, Cards.Named("Jade Statue"), 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        Cast(game, Cards.Named("Creeping Renaissance"));
        Assert.Equal(Zone.Hand, game.State.Object(statue).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Burning Curiosity", "Council of the Absolute", "Creeping Renaissance", "Crowd-Control Warden", "Due Respect", "Gideon's Triumph", "Goblin Festival", "Loki, God of Mischief",
                     "Luxurious Locomotive", "Nahiri's Lithoforming", "Necromentia", "Sigardian Paladin", "Tidewalker", "Trade Secrets", "Zidane, Tantalus Thief",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
