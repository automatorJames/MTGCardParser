using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety: override batch 91 — copies that enter with something extra.
/// </summary>
public sealed class EngineRoundOneHundredNinetyTests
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

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void UndercoverOperativeGetsAShieldCounterOnlyCopyingYourOwnCreature(int owner, int shields)
    {
        var game = Started();
        Put(game, Cards.Named("Hill Giant"), owner);
        var operative = Put(game, Cards.Named("Undercover Operative"), 0, Zone.Hand);

        game.MoveToZone(operative, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal("Hill Giant", game.State.Object(operative).Card.Name);
        Assert.Equal(shields, game.State.Object(operative).CountersOf("shield"));
    }

    [Fact]
    public void SparkDoubleCopiesALegendaryCreatureWithACounterAndWithoutLegendary()
    {
        var game = Started();
        var gisela = Put(game, Cards.Named("Gisela, Blade of Goldnight"), 0);
        var spark = Put(game, Cards.Named("Spark Double"), 0, Zone.Hand);

        game.MoveToZone(spark, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, gisela));
        Assert.Equal(Zone.Battlefield, Where(game, spark));
        var traits = Characteristics.Of(game.State, game.State.Object(spark));
        Assert.Equal("Gisela, Blade of Goldnight", game.State.Object(spark).Card.Name);
        Assert.Equal(6, traits.Power);
        Assert.DoesNotContain("Legendary", traits.Supertypes);
    }

    [Fact]
    public void SparkDoubleCopiesAPlaneswalkerWithAnExtraLoyaltyCounter()
    {
        var game = Started();
        Put(game, Cards.Named("Garruk Relentless // Garruk, the Veil-Cursed"), 0);
        var spark = Put(game, Cards.Named("Spark Double"), 0, Zone.Hand);

        game.MoveToZone(spark, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, spark));
        Assert.Equal(4, game.State.Object(spark).CountersOf("loyalty"));
    }
}
