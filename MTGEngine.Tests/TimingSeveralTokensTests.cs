using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Create x 1/1 white halfling creature tokens and x food tokens" (Farmer Cotton) and "instead create a food token and a treasure
/// token" (Bilbo, Fellow Conspirator): tokens of different kinds made in one effect, each as many as its own count says.
/// </summary>
public sealed class TimingSeveralTokensTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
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
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static int Tokens(Game game, string subtype) => game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains(subtype));

    [Fact]
    public void Farmer_cotton_makes_x_halflings_and_x_foods()
    {
        var game = Started();
        foreach (var land in new[] { "Forest", "Plains", "Forest", "Forest" })
            Put(game, Cards.Basic(land), 0);
        var cotton = Put(game, Cards.Named("Farmer Cotton"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cotton), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(cotton).Zone);
        Assert.Equal(2, Tokens(game, "Halfling"));
        Assert.Equal(2, Tokens(game, "Food"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Bilbo_adds_a_treasure_to_each_food(bool bilbo, int treasures)
    {
        var game = Started();
        if (bilbo)
            Put(game, Cards.Named("Bilbo, Fellow Conspirator"), 0);
        Put(game, Cards.Named("Gilded Goose"), 0);
        Settle(game);

        Assert.Equal(1, Tokens(game, "Food"));
        Assert.Equal(treasures, Tokens(game, "Treasure"));
    }
}
