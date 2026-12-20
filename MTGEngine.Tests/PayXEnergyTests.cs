using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"{w}{u}{u}, {t}, pay x {e}: draw x cards" (Sphinx of the Revelation): x chosen as the cost is paid, no more than the energy you have.</summary>
public sealed class PayXEnergyTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Most : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Sphinx_draws_as_many_cards_as_energy_paid()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new Most(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, P0);
            return id;
        }
        Put(Cards.Basic("Plains"));
        Put(Cards.Basic("Island"));
        Put(Cards.Basic("Island"));
        var sphinx = Put(Cards.Named("Sphinx of the Revelation"));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new EnergyChanged(P0, 3));
        var hand = game.State.Player(P0).Hand.Count;

        var activate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == sphinx).ToList();
        Assert.NotEmpty(activate);
        game.Take(activate.First(), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(0, game.State.Player(P0).Energy);
        Assert.Equal(hand + 3, game.State.Player(P0).Hand.Count);
    }
}
