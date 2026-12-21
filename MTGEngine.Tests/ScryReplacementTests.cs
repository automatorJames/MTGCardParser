using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "If you would scry a number of cards, scry that many cards plus one instead" (Kenessos, Priest of Thassa) and "if you would scry
/// a number of cards, draw that many cards instead" (Eligeth, Crossroads Augur), seen through Opt's "scry 1. Draw a card."
/// </summary>
public sealed class ScryReplacementTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Watches : IDecisionMaker
    {
        public int Looked = -1;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: var prompt } looked && prompt.StartsWith("Scry", StringComparison.Ordinal))
            {
                Looked = looked.Candidates.Count;
                return DecisionResponse.Of(Array.Empty<TargetRef>());
            }
            return decision switch
            {
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static (Game game, Watches agent, int hand) CastOpt(string permanent)
    {
        var agent = new Watches();
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, agent, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        Put(Cards.Named(permanent), Zone.Battlefield);
        Put(Cards.Basic("Island"), Zone.Battlefield);
        var opt = Put(Cards.Named("Opt"), Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count - 1;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == opt), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        return (game, agent, hand);
    }

    [Fact]
    public void Kenessos_scries_one_card_more()
    {
        var (game, agent, hand) = CastOpt("Kenessos, Priest of Thassa");
        Assert.Equal(2, agent.Looked);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Eligeth_draws_instead_of_scrying()
    {
        var (game, agent, hand) = CastOpt("Eligeth, Crossroads Augur");
        Assert.Equal(-1, agent.Looked);
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
    }
}
