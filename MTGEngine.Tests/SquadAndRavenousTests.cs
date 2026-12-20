using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Squad (paid any number of times as the creature is cast; as it enters, that many token copies of it) and ravenous (it
/// enters with X +1/+1 counters; with X of 5 or more, its controller draws a card as it enters).
/// </summary>
public sealed class SquadAndRavenousTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent(int x) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(x, asked.Min, asked.Max)),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Started(int x = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(x), new EagerAgent(0), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new SummoningSicknessCleared(P0));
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
    }

    [Fact]
    public void Squad_paid_once_makes_one_token_copy()
    {
        var game = Started();
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"));
        var brigade = Put(game, Cards.Named("Galadhrim Brigade"), Zone.Hand);

        Cast(game, brigade);

        // {2}{g} and one squad payment of {1}{g}: six forests.
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Galadhrim Brigade"));
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Galadhrim Brigade" && x.IsToken);
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(4, 0)]
    public void Ravenous_enters_with_x_counters_and_draws_at_five(int x, int drawn)
    {
        var game = Started(x);
        for (var i = 0; i < x + 3; i++)
            Put(game, Cards.Basic("Forest"));
        var guard = Put(game, Cards.Named("Tyrant Guard"), Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;

        Cast(game, guard);

        Assert.Equal(x, game.State.Object(guard).CountersOf("+1/+1"));
        Assert.Equal(hand - 1 + drawn, game.State.Player(P0).Hand.Count);
    }
}
