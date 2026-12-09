using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-three: override batch 148 — cards counted executable whose costs could never be paid
/// (cumulative upkeep of adding mana, flipping a coin or drawing; ward of getting poison counters; "sacrifice a creature and
/// a swamp"; "unless they sacrifice that artifact"; "two cards from a single graveyard"), and references that read nothing
/// or the wrong thing (the attached permanent a condition names, what "… this way" found, the permanents "if you control
/// …" tests for, "an X and a Y" read as either).
/// </summary>
public sealed class EngineRoundTwoHundredFiftyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no as told, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    /// <summary>A card in the first player's hand, cast (with mana for it unless <paramref name="flush"/> is false) and resolved.</summary>
    static ObjectId Cast(Game game, CardDefinition card, bool flush = true)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        if (flush)
            Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static bool CanActivate(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    /// <summary>Activates a permanent's ability, the nth (by index) where it has several (with mana for it unless <paramref name="flush"/> is false), and resolves it.</summary>
    static void Activate(Game game, ObjectId source, bool flush = true, int nth = 0)
    {
        if (flush)
            Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).OrderBy(x => x.Index).ElementAt(nth), P0);
        Settle(game);
    }

    /// <summary>The next turn, <paramref name="player"/>'s, to the beginning of its upkeep, with what triggers there resolved.</summary>
    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    static CardDefinition Bear(string name = "Bear", string cost = "{1}{G}", int power = 2) => Cards.Vanilla(name, cost, power, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int Treasures(Game game, PlayerId player) => game.State.Battlefield.Count(x => x.Controller == player && x.Card.Subtypes.Contains("Treasure"));

    // --- Cumulative upkeep of an action the engine couldn't pay ---------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BraidOfFireIsKeptByAddingRedMana(bool pays)
    {
        // "Cumulative upkeep—Add {R}." The upkeep was never payable, so it was always sacrificed.
        var game = Started(new EagerAgent(pays));
        var braid = Put(game, Cards.Named("Braid of Fire"), 0);

        Upkeep(game, P0);

        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, Where(game, braid));
        Assert.Equal(pays ? 1 : 0, game.P0().Pool.Of(Color.Red));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KarplusanMinotaurIsKeptByFlippingACoin(bool pays)
    {
        // "Cumulative upkeep—Flip a coin."
        var game = Started(new EagerAgent(pays));
        var minotaur = Put(game, Cards.Named("Karplusan Minotaur"), 0);

        Upkeep(game, P0);

        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, Where(game, minotaur));
        Assert.Equal(pays ? 1 : 0, game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PsychicVortexIsKeptByDrawingACard(bool pays)
    {
        // "Cumulative upkeep—Draw a card."
        var game = Started(new EagerAgent(pays));
        var vortex = Put(game, Cards.Named("Psychic Vortex"), 0);
        var hand = Hand(game, P0);

        Upkeep(game, P0);

        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, Where(game, vortex));
        Assert.Equal(hand + (pays ? 1 : 0), Hand(game, P0));
    }

    [Fact]
    public void TwoAgeCountersAreTwoRedTwoFlipsAndTwoDraws()
    {
        // Cumulative upkeep with two age counters (one before, one put on at this upkeep): the action twice over.
        var game = Started();
        var braid = Put(game, Cards.Named("Braid of Fire"), 0);
        var minotaur = Put(game, Cards.Named("Karplusan Minotaur"), 0);
        var vortex = Put(game, Cards.Named("Psychic Vortex"), 0);
        foreach (var aged in new[] { braid, minotaur, vortex })
            game.Emit(new CountersChanged(aged, "age", 1));
        var hand = Hand(game, P0);

        Upkeep(game, P0);

        Assert.All(new[] { braid, minotaur, vortex }, x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        Assert.All(new[] { braid, minotaur, vortex }, x => Assert.Equal(2, game.State.Object(x).CountersOf("age")));
        Assert.Equal(2, game.P0().Pool.Of(Color.Red));
        Assert.Equal(2, game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip"));
        Assert.Equal(hand + 2, Hand(game, P0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JotunGruntsTwoAgeCountersAreTwoCardsFromEachOfTwoGraveyards(bool twoEach)
    {
        // Two age counters: "two cards from a single graveyard" twice, each time from one graveyard, not the same both times.
        // Two in one graveyard and one in the other isn't enough.
        var game = Started();
        var grunt = Put(game, Cards.Named("Jötun Grunt"), 0);
        game.Emit(new CountersChanged(grunt, "age", 1));
        var cards = new[] { Put(game, Bear("Mine"), 0, Zone.Graveyard), Put(game, Bear("Mine too"), 0, Zone.Graveyard), Put(game, Bear("Theirs"), 1, Zone.Graveyard) }.ToList();
        if (twoEach)
            cards.Add(Put(game, Bear("Theirs too"), 1, Zone.Graveyard));

        Upkeep(game, P0);

        Assert.Equal(twoEach ? Zone.Battlefield : Zone.Graveyard, Where(game, grunt));
        Assert.All(cards, x => Assert.Equal(twoEach ? Zone.Library : Zone.Graveyard, Where(game, x)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JotunGruntsUpkeepTakesTwoCardsFromOneGraveyard(bool oneGraveyardHasTwo)
    {
        // "Cumulative upkeep—Put two cards from a single graveyard on the bottom of their owner's library." One card in
        // each graveyard was paid with as two cards before.
        var game = Started();
        var grunt = Put(game, Cards.Named("Jötun Grunt"), 0);
        var mine = Put(game, Bear("Mine"), 0, Zone.Graveyard);
        var theirs = Put(game, Bear("Theirs"), 1, Zone.Graveyard);
        var second = oneGraveyardHasTwo ? Put(game, Bear("Second"), 1, Zone.Graveyard) : (ObjectId?)null;

        Upkeep(game, P0);

        Assert.Equal(oneGraveyardHasTwo ? Zone.Battlefield : Zone.Graveyard, Where(game, grunt));
        Assert.Equal(Zone.Graveyard, Where(game, mine));
        Assert.Equal(oneGraveyardHasTwo ? Zone.Library : Zone.Graveyard, Where(game, theirs));
        if (second is { } other)
        {
            Assert.Equal(Zone.Library, Where(game, other));
            Assert.Contains(other, game.P1().Library.TakeLast(2));
        }
    }

    // --- Ward and "unless" payments -------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheSerpentSocietysWardIsPaidWithFivePoisonCounters(bool pays)
    {
        // "Ward—Get five poison counters." The spell was always countered.
        var game = Started(new EagerAgent(pays));
        var society = Put(game, Cards.Named("The Serpent Society"), 1);

        Cast(game, Cards.Named("Lightning Bolt"));

        Assert.Equal(pays ? 5 : 0, game.P0().Poison);
        Assert.Equal(pays ? 3 : 0, game.State.Object(society).Damage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CurseArtifactsVictimMaySacrificeTheArtifactInstead(bool sacrifices)
    {
        // "At the beginning of the upkeep of enchanted artifact's controller, this Aura deals 2 damage to that player unless
        // they sacrifice that artifact." The sacrifice was never payable.
        var game = Started(new EagerAgent(), new EagerAgent(sacrifices));
        var blade = Put(game, Cards.Named("Blade of the Bloodchief"), 1);
        var curse = Put(game, Cards.Named("Curse Artifact"), 0);
        game.Emit(new Attached(curse, blade));

        Upkeep(game, P1);

        Assert.Equal(sacrifices ? Zone.Graveyard : Zone.Battlefield, Where(game, blade));
        Assert.Equal(sacrifices ? 20 : 18, Life(game, P1));
    }

    // --- "… and …" as one cost; "… or …" as one permanent ---------------------------------------------------------------

    [Fact]
    public void VisceridDroneSacrificesACreatureAndASwamp()
    {
        // "{T}, Sacrifice a creature and a swamp: Destroy target nonartifact creature." Never activatable before.
        var game = Started();
        var drone = Put(game, Cards.Named("Viscerid Drone"), 0);
        var swamp = Put(game, Cards.Basic("Swamp"), 0);
        var victim = Put(game, Bear("Victim"), 1);

        Activate(game, drone);

        Assert.Equal(Zone.Graveyard, Where(game, swamp));
        Assert.Equal(Zone.Graveyard, Where(game, drone));
        Assert.Equal(Zone.Graveyard, Where(game, victim));
    }

    [Fact]
    public void VisceridDroneNeedsTheSwampToo()
    {
        var game = Started();
        var drone = Put(game, Cards.Named("Viscerid Drone"), 0);
        Put(game, Bear(), 0);

        Assert.False(CanActivate(game, drone));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KyscuDrakeSacrificesItselfAndASpittingDrake(bool withSpitter)
    {
        // "Sacrifice this creature and a creature named Spitting Drake: Search your library for a card named Viashivan Dragon …"
        var game = Started();
        var kyscu = Put(game, Cards.Named("Kyscu Drake"), 0);
        var spitter = Put(game, withSpitter ? Cards.Named("Spitting Drake") : Bear(), 0);

        Assert.Equal(withSpitter, CanActivate(game, kyscu));
        if (!withSpitter)
            return;
        Activate(game, kyscu, nth: 1);

        Assert.Equal(Zone.Graveyard, Where(game, kyscu));
        Assert.Equal(Zone.Graveyard, Where(game, spitter));
    }

    [Fact]
    public void AngelsHeraldLeavesEachColorACreatureOfItsOwn()
    {
        // "{2}{W}, {T}, Sacrifice a green creature, a white creature, and a blue creature": the green-blue creature is the
        // only blue one, so the green one is the plain green creature (the first offered would have been the green-blue
        // one), and the white one the Herald itself.
        var game = Started();
        var herald = Put(game, Cards.Named("Angel's Herald"), 0);
        var greenBlue = Put(game, Bear("Green-Blue", "{G}{U}"), 0);
        var green = Put(game, Bear("Green", "{G}"), 0);

        Activate(game, herald);

        Assert.Equal(Zone.Graveyard, Where(game, greenBlue));
        Assert.Equal(Zone.Graveyard, Where(game, green));
        Assert.Equal(Zone.Graveyard, Where(game, herald));
    }

    [Fact]
    public void AngelsHeraldNeedsABlueCreature()
    {
        var game = Started();
        var herald = Put(game, Cards.Named("Angel's Herald"), 0);
        Put(game, Bear("Green", "{G}"), 0);
        Put(game, Bear("White", "{W}"), 0);

        Assert.False(CanActivate(game, herald));
    }

    [Fact]
    public void SwordOfTheAgesDealsTheTotalPowerOfTheCreaturesSacrificed()
    {
        // "{T}, Sacrifice this artifact and any number of creatures you control: This artifact deals X damage to any target,
        // where X is the total power of the creatures sacrificed this way, then exile this artifact and those creature cards."
        var game = Started();
        var sword = Put(game, Cards.Named("Sword of the Ages"), 0);
        game.Emit(new Untapped(sword));
        var two = Put(game, Bear("Two"), 0);
        var three = Put(game, Bear("Three", power: 3), 0);

        Activate(game, sword);

        Assert.Equal(15, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, sword));
        Assert.Equal(Zone.Exile, Where(game, two));
        Assert.Equal(Zone.Exile, Where(game, three));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SkullportMerchantSacrificesACreatureOrATreasureNotBoth(bool creatureToo)
    {
        // "{1}{B}, Sacrifice another creature or a Treasure: Draw a card." Lowered as "and", which now would take both.
        var game = Started();
        var merchant = Put(game, Cards.Named("Skullport Merchant"), 0);
        Settle(game);
        var bear = creatureToo ? Put(game, Bear(), 0) : (ObjectId?)null;
        var hand = Hand(game, P0);
        Assert.Equal(1, Treasures(game, P0));

        Activate(game, merchant);

        Assert.Equal(hand + 1, Hand(game, P0));
        // One of the two is gone, the other left.
        var left = Treasures(game, P0) + (bear is { } b && Where(game, b) == Zone.Battlefield ? 1 : 0);
        Assert.Equal(creatureToo ? 1 : 0, left);
        Assert.Equal(Zone.Battlefield, Where(game, merchant));
    }

    // --- What a condition names, read by the branch ----------------------------------------------------------------------

    [Theory]
    [InlineData(true, 7)]
    [InlineData(false, 5)]
    public void ShapeOfTheWiitigoCountsAnAttackOnYourOwnTurn(bool attacked, int counters)
    {
        // "At the beginning of your upkeep, put a +1/+1 counter on enchanted creature if it attacked or blocked since your
        // last upkeep. Otherwise, remove a +1/+1 counter from it." It read only the turn before, and "enchanted creature"
        // and "it" weren't the creature at all.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var shape = Put(game, Cards.Named("Shape of the Wiitigo"), 0);
        game.Emit(new Attached(shape, bear));
        Settle(game);
        Assert.Equal(6, game.State.Object(bear).CountersOf("+1/+1"));
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [bear]));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));

        Upkeep(game, P0);

        Assert.Equal(counters, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void ShapeOfTheWiitigoCountsABlockOnTheOpponentsTurn()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var shape = Put(game, Cards.Named("Shape of the Wiitigo"), 0);
        game.Emit(new Attached(shape, bear));
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        var raider = Put(game, Bear("Raider"), 1);
        game.Emit(new BlockersDeclared(P0, [(bear, raider)]));

        Upkeep(game, P0);

        Assert.Equal(7, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData("{R}", true)]
    [InlineData("{G}", false)]
    public void RayOfFrostTapsTheRedCreatureItEnchants(string cost, bool tapped)
    {
        // "When this Aura enters, if enchanted creature is red, tap it." "It" was the aura.
        var game = Started();
        var creature = Put(game, Bear("Creature", cost), 1);

        var ray = Cast(game, Cards.Named("Ray of Frost"));

        Assert.Equal(creature, game.State.Object(ray).AttachedTo);
        Assert.Equal(tapped, game.State.Object(creature).Tapped);
        Assert.False(game.State.Object(ray).Tapped);
    }

    [Theory]
    [InlineData("Vampire", 2)]
    [InlineData("Bear", 1)]
    public void BladeOfTheBloodchiefGrowsTheEquippedCreatureWhenAnotherDies(string type, int counters)
    {
        // "Whenever a creature dies, put a +1/+1 counter on equipped creature. If equipped creature is a Vampire, put two
        // +1/+1 counters on it instead." "It" was the creature that died.
        var game = Started();
        var wearer = Put(game, Cards.Vanilla("Wearer", "{1}{B}", 2, 2, type), 0);
        var blade = Put(game, Cards.Named("Blade of the Bloodchief"), 0);
        game.Emit(new Attached(blade, wearer));
        var victim = Put(game, Bear("Victim"), 1);

        game.Destroy(victim);
        Settle(game);

        Assert.Equal(counters, game.State.Object(wearer).CountersOf("+1/+1"));
    }

    [Fact]
    public void DarkTemperDestroysTheTargetNotYourBlackPermanents()
    {
        // "Dark Temper deals 2 damage to target creature. If you control a black permanent, destroy the creature instead."
        // "The creature" was bound to the black permanents the condition found.
        var game = Started();
        var shade = Put(game, Bear("Shade", "{B}"), 0);
        var victim = Put(game, Cards.Vanilla("Victim", "{3}{G}", 4, 4), 1);

        Cast(game, Cards.Named("Dark Temper"));

        Assert.Equal(Zone.Battlefield, Where(game, shade));
        Assert.Equal(Zone.Graveyard, Where(game, victim));
    }

    [Fact]
    public void IcyBlastKeepsTheTappedTargetsTappedNotYourFerociousCreature()
    {
        // "Tap X target creatures. Ferocious — If you control a creature with power 4 or greater, those creatures don't untap
        // during their controllers' next untap steps." "Those creatures" were the creatures the condition found.
        var game = Started();
        var big = Put(game, Cards.Vanilla("Big", "{3}{G}", 4, 4), 0);
        game.Emit(new Tapped(big, null));
        var bear = Put(game, Bear(), 1);
        Lands(game, "Island", 2);

        Cast(game, Cards.Named("Icy Blast"), flush: false);
        Assert.True(game.State.Object(bear).Tapped);

        game.PlayTurn(P1);
        Assert.True(game.State.Object(bear).Tapped);
        game.PlayTurn(P0);
        Assert.False(game.State.Object(big).Tapped);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void UrzasMineNeedsBothThePowerPlantAndTheTower(bool powerPlant, int mana)
    {
        // "{T}: Add {C}. If you control an Urza's Power-Plant and an Urza's Tower, add {C}{C} instead." Either was enough.
        var game = Started();
        var mine = Put(game, Cards.Named("Urza's Mine"), 0);
        Put(game, Cards.Named("Urza's Tower"), 0);
        if (powerPlant)
            Put(game, Cards.Named("Urza's Power Plant"), 0);

        Activate(game, mine, flush: false);

        Assert.Equal(mana, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void KamiOfTerribleSecretsNeedsAnArtifactAndAnEnchantment(bool enchantment, int drawn)
    {
        // "When this creature enters, if you control an artifact and an enchantment, you draw a card and you gain 1 life."
        var game = Started();
        Put(game, Cards.Named("Blade of the Bloodchief"), 0);
        if (enchantment)
            Put(game, Cards.Named("Braid of Fire"), 0);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Kami of Terrible Secrets"), 0);
        Settle(game);

        Assert.Equal(hand + drawn, Hand(game, P0));
        Assert.Equal(20 + drawn, Life(game, P0));
    }

    [Fact]
    public void ProfaneProcessionTransformsOnceThreeCardsAreExiledWithIt()
    {
        // "{3}{W}{B}: Exile target creature. Then if there are three or more cards exiled with Profane Procession, transform
        // it." "It" was the exiled cards.
        var game = Started();
        var procession = Put(game, Cards.Named("Profane Procession // Tomb of the Dusk Rose"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear($"Victim {i}"), 1);

        Activate(game, procession);
        Activate(game, procession);
        Assert.False(game.State.Object(procession).Transformed);
        Activate(game, procession);

        Assert.True(game.State.Object(procession).Transformed);
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void VraskaGivesTheTreasureToTheOpponentWhosePermanentSheDestroys(int lands, bool destroys)
    {
        // "When Vraska enters, if you control six or more lands, destroy target permanent an opponent controls. They create a
        // Treasure token." You got the treasure.
        var game = Started();
        Lands(game, "Swamp", lands);
        var victim = Put(game, Bear("Victim"), 1);

        Put(game, Cards.Named("Vraska, the Cutting Glare"), 0);
        Settle(game);

        Assert.Equal(destroys ? Zone.Graveyard : Zone.Battlefield, Where(game, victim));
        Assert.Equal(destroys ? 1 : 0, Treasures(game, P1));
        Assert.Equal(0, Treasures(game, P0));
    }
}
