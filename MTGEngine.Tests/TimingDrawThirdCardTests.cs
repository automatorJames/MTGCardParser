using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "When you draw your third card in a turn, …" and "whenever you draw your third card each turn, …": the trigger fires on the
/// third card a player draws in a turn, not the second or the fourth (Sneaky Snacker returns from the graveyard, Mindless
/// Conscription amasses).
/// </summary>
public sealed class TimingDrawThirdCardTests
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

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Sneaky_snacker_returns_on_the_third_draw(int draws, bool returned)
    {
        var game = Started();
        var snacker = Put(game, Cards.Named("Sneaky Snacker"), 0, Zone.Graveyard);
        for (var i = 0; i < draws; i++)
        {
            game.Draw(P0, 1);
            Settle(game);
        }

        Assert.Equal(returned ? Zone.Battlefield : Zone.Graveyard, game.State.Object(snacker).Zone);
        if (returned)
            Assert.True(game.State.Object(snacker).Tapped);
    }

    [Fact]
    public void Mindless_conscription_amasses_on_the_third_draw_only()
    {
        var game = Started();
        Put(game, Cards.Named("Mindless Conscription"), 0);
        Settle(game);
        int Army() => game.BattlefieldOf(0).Where(x => x.IsToken && x.Card.Subtypes.Contains("Army")).Sum(x => x.CountersOf("+1/+1"));
        Assert.Equal(3, Army());

        for (var i = 0; i < 4; i++)
        {
            game.Draw(P0, 1);
            Settle(game);
        }

        Assert.Equal(6, Army());
    }
}
