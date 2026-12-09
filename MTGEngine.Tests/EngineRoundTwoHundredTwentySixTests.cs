using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-six: a domain-reduced upkeep cost, a while-equipped static during your turn, and landwalk chosen at a delayed upkeep (override batch 121).
/// </summary>
public sealed class EngineRoundTwoHundredTwentySixTests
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

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void DracoUpkeepCostsTwoLessPerBasicLandType()
    {
        var game = Started();
        var draco = Put(game, Cards.Named("Draco"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Settle(game);

        // Three basic land types: {10} less {6} is {4}.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(draco).Zone);
        Assert.Equal(4, game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void DracoIsSacrificedWhenTheReducedCostCantBePaid()
    {
        var game = Started();
        var draco = Put(game, Cards.Named("Draco"), 0);
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);

        // One basic land type: {8}, and only seven lands.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(draco).Zone);
    }

    [Fact]
    public void CloudHasDoubleStrikeAndIndestructibleWhileEquippedDuringYourTurn()
    {
        var game = Started();
        var cloud = Put(game, Cards.Named("Cloud, Planet's Champion"), 0);
        Settle(game);
        Assert.False(Traits(game, cloud).HasKeyword("DoubleStrike"));

        var sword = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new Attached(sword, cloud));
        Settle(game);

        Assert.True(Traits(game, cloud).HasKeyword("DoubleStrike"));
        Assert.True(Traits(game, cloud).HasKeyword("Indestructible"));
    }

    [Fact]
    public void GiantSlugGainsLandwalkOfTheTypeChosenAtYourNextUpkeep()
    {
        var game = Started();
        var slug = Put(game, Cards.Named("Giant Slug"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);

        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == slug), P0);
        Settle(game);
        Assert.Null(game.State.Object(slug).Chosen("LandType"));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        var chosen = game.State.Object(slug).Chosen("LandType");
        Assert.NotNull(chosen);
        Assert.True(Traits(game, slug).HasKeyword(chosen + "walk"));
    }
}
