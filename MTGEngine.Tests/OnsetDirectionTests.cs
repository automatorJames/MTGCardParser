using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Left and right in a two-player game (override 983): the nearest opponent in either direction and the player to your right are
/// the one opponent, so Mystic Barrier's and Pramikon's choices and attack limits change nothing, Teyo's -2 is its loyalty cost
/// alone, and Bucknard's Everfull Purse goes to the opponent.
/// </summary>
public sealed class OnsetDirectionTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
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

    static Game Started(bool yes = true, int seed = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(yes), new PassiveAgent(), seed);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;


    [Fact]
    public void Teyos_minus_two_costs_loyalty_and_does_nothing_else_with_two_players()
    {
        var game = Started();
        var teyo = Put(game, Cards.Named("Teyo, Geometric Tactician"), 0);
        Settle(game);
        var loyalty = game.State.Object(teyo).CountersOf("loyalty");
        var minusTwo = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == teyo).ToList();
        Assert.Equal(2, minusTwo.Count);

        game.Take(minusTwo[1], P0);
        Settle(game);

        Assert.Equal(loyalty - 2, game.State.Object(teyo).CountersOf("loyalty"));
    }

    [Fact]
    public void Pramikon_and_mystic_barrier_leave_the_one_opponent_attackable()
    {
        var game = Started();
        Put(game, Cards.Named("Pramikon, Sky Rampart"), 0);
        Put(game, Cards.Named("Mystic Barrier"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Empty(game.State.Stack);
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Mystic Barrier");
    }

    [Fact]
    public void Bucknards_everfull_purse_makes_treasures_for_the_roll_and_goes_to_the_opponent()
    {
        var game = Started();
        Lands(game, "Island", 1);
        var purse = Put(game, Cards.Named("Bucknard's Everfull Purse"), 0);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == purse), P0);
        Settle(game);

        Assert.InRange(game.LastDieRoll, 1, 4);
        Assert.Equal(game.LastDieRoll, game.State.Battlefield.Count(x => x.IsToken && x.Card.Name == "Treasure" && x.Controller == P0));
        Assert.Equal(P1, game.State.Object(purse).Controller);
    }
}
