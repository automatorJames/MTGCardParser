using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-two: override batch 71 — traps for cards put into a graveyard and a creature spell
/// countered, spell mastery folded into the line it changes, the damage dealt to a creature this turn, the life lost in an
/// exchange — and, found on the way, "that much" after a cost that removes counters.
/// </summary>
public sealed class EngineRoundOneHundredSixtyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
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

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    static void Mastery(Game game, int spells)
    {
        for (var i = 0; i < spells; i++)
            Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
    }

    // --- Traps ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void RavenousTrapIsFreeOnceAnOpponentHadThreeCardsPutIntoTheirGraveyard(int milled, bool free)
    {
        var game = Started();
        for (var i = 0; i < milled; i++)
            Put(game, Bear(), 1, Zone.Graveyard);
        var trap = Put(game, Cards.Named("Ravenous Trap"), 0, Zone.Hand);

        Assert.Equal(free, CanCast(game, trap));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void SummoningTrapIsFreeOnceAnOpponentCounteredYourCreatureSpell(int counterer, bool free)
    {
        var game = Started();
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var bear = CastOnly(game, Bear());
        game.CounterSpell(bear, by: new PlayerId(counterer));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        var trap = Put(game, Cards.Named("Summoning Trap"), 0, Zone.Hand);

        Assert.Equal(free, CanCast(game, trap));
    }

    // --- Spell mastery -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, 3)]
    [InlineData(1, 2)]
    public void NissasPilgrimageFindsAThirdForestWithSpellMastery(int spells, int found)
    {
        var game = Started();
        Mastery(game, spells);
        Flush(game);
        var hand = Hand(game, P0);
        var forests = OnBattlefield(game, "Forest");

        CastOnly(game, Cards.Named("Nissa's Pilgrimage"));
        Settle(game);

        Assert.Equal(forests + 1, OnBattlefield(game, "Forest"));
        Assert.Equal(hand + found - 1, Hand(game, P0));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    public void GatherThePackTakesASecondCreatureWithSpellMastery(int spells, int taken)
    {
        var game = Started();
        Mastery(game, spells);
        for (var i = 0; i < 3; i++)
            Put(game, Bear($"Bear {i}"), 0, Zone.Library);
        Flush(game);
        var hand = Hand(game, P0);

        CastOnly(game, Cards.Named("Gather the Pack"));
        Settle(game);

        Assert.Equal(hand + taken, Hand(game, P0));
        Assert.Equal(3 - taken, game.State.Player(P0).Graveyard.Count(x => game.State.Object(x).Card.Name.StartsWith("Bear")));
    }

    // --- Amounts -------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void TangledColonyMakesARatForEachDamageDealtToItThisTurn(int damage)
    {
        var game = Started();
        var colony = Put(game, Cards.Named("Tangled Colony"), 0);
        if (damage > 0)
            game.Emit(new DamageDealt(null, TargetRef.Of(colony), damage, false));

        game.Destroy(colony);
        Settle(game);

        Assert.Equal(damage, OnBattlefield(game, "Rat"));
    }

    [Theory]
    [InlineData(5, 15)]
    [InlineData(25, 0)]
    public void MisterNegativeDrawsTheLifeLostInTheExchange(int theirs, int drawn)
    {
        var game = Started();
        game.ChangeLife(P1, theirs - 20, "test");
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Mister Negative"), 0);
        Settle(game);

        Assert.Equal(theirs, game.State.Player(P0).Life);
        Assert.Equal(hand + drawn, Hand(game, P0));
    }

    [Fact]
    public void RelicAmuletDealsDamageEqualToTheCountersItsCostRemoved()
    {
        // "{2}, {t}, remove all charge counters from this artifact: It deals that much damage to target creature."
        var game = Started();
        var amulet = Put(game, Cards.Named("Relic Amulet"), 0);
        game.Emit(new CountersChanged(amulet, "charge", 3));
        var wall = Put(game, Cards.Vanilla("Wall", "{3}", 0, 5), 1);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == amulet).MaxBy(x => x.Index), P0);
        Settle(game);

        Assert.Equal(0, game.State.Object(amulet).CountersOf("charge"));
        Assert.Equal(3, game.State.Object(wall).Damage);
    }
}
