using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-nine: override batch 96, "during your turn, you may play …" as the standing permission it is.
/// </summary>
public sealed class EngineRoundOneHundredNinetyNineTests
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

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static ObjectId ExiledWith(Game game, ObjectId source, CardDefinition card)
    {
        var exiled = Put(game, card, 0, Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, exiled, game.State.Object(exiled).ZoneChangeCount)));
        return exiled;
    }

    [Fact]
    public void LeonardoLetsYouCastSmallCreaturesFromYourGraveyardDuringYourTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Leonardo, Sewer Samurai"), 0);
        var small = Put(game, Cards.Vanilla("Small", "{G}", 1, 3), 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        Flush(game);

        Assert.True(Castable(game, small));
        Assert.False(Castable(game, bear));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == small), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, small));
        Assert.Equal(1, game.State.Object(small).CountersOf("finality"));
    }

    [Fact]
    public void LeonardosPermissionIsOnlyDuringYourTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Leonardo, Sewer Samurai"), 0);
        var small = Put(game, Cards.Vanilla("Small", "{G}", 1, 3) with { Keywords = ["Flash"] }, 0, Zone.Graveyard);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Flush(game);

        Assert.False(Castable(game, small));
    }

    [Fact]
    public void TheaterOfHorrorsLetsYouPlayItsCardsOnceAnOpponentHasLostLife()
    {
        var game = Started();
        var theater = Put(game, Cards.Named("Theater of Horrors"), 0);
        var bear = ExiledWith(game, theater, Bear());
        Flush(game);
        Assert.False(Castable(game, bear));

        game.ChangeLife(P1, -1, "test");

        Assert.True(Castable(game, bear));
    }

    [Fact]
    public void ValgavothLetsYouCastItsCardsForLifeEqualToTheirManaValue()
    {
        var game = Started();
        var valgavoth = Put(game, Cards.Named("Valgavoth, Terror Eater"), 0);
        var bear = ExiledWith(game, valgavoth, Bear());

        Assert.True(Castable(game, bear));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void RepelCalamityTakesACreatureWithEitherPowerOrToughnessHighEnough()
    {
        // Found on the way: "power or toughness 4 or greater" needed both.
        var game = Started();
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 1, 5), 1);
        Flush(game);

        CastOnly(game, Cards.Named("Repel Calamity"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, wall));
    }
}
