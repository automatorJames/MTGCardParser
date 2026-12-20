using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"As long as this creature is paired with another creature, each of those creatures has 'when this creature dies, you may return it to the battlefield under its owner's control at the beginning of your next upkeep'" (Breathkeeper Seraph): the delay is the granted trigger's.</summary>
public sealed class SoulbondDelayedReturnTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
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
    [InlineData(true)]
    [InlineData(false)]
    public void A_paired_creature_returns_at_your_next_upkeep(bool paired)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 30));
        var game = GameExtensions.Started(deck, deck, new Yes(), new PassiveAgent(), 7);
        ObjectId Put(CardDefinition card)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, P0);
            return id;
        }
        var seraph = Put(Cards.Named("Breathkeeper Seraph"));
        var bear = Put(Cards.Named("Grizzly Bears"));
        Settle(game);
        if (!paired)
            game.Emit(new Unpaired(seraph));
        Assert.Equal(paired, game.State.Object(bear).PairedWith == seraph);

        game.Destroy(bear);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(paired, game.State.Battlefield.Any(x => x.Card.Name == "Grizzly Bears"));
    }
}
