using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Choose a player at random. That player exiles an instant or sorcery card from their graveyard" (Wildfire Devils): either
/// player, chosen by no one, and "that player" is the one drawn.
/// </summary>
public sealed class RandomPlayerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Declines : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: false),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Wildfire_devils_draws_either_player_and_that_player_exiles()
    {
        var drawn = new HashSet<PlayerId>();
        for (var seed = 1; seed <= 12; seed++)
        {
            var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
            var game = Game.Start([deck, deck], [new Declines(), new Declines()], seed: seed, handSize: 0, shuffle: false);
            game.Emit(new StepBegan(Step.Main1, P0));
            ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
            {
                var id = new ObjectId(game.State.NextObjectId);
                game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
                game.MoveToZone(id, zone, owner);
                return id;
            }
            var mine = Put(Cards.Named("Lightning Bolt"), P0, Zone.Graveyard);
            var theirs = Put(Cards.Named("Lightning Bolt"), P1, Zone.Graveyard);
            Put(Cards.Named("Wildfire Devils"), P0, Zone.Battlefield);
            game.CheckStateAndTriggers();
            while (game.State.Stack.Count > 0)
            {
                game.ResolveStack();
                game.CheckStateAndTriggers();
            }

            var exiled = new[] { (P0, mine), (P1, theirs) }.Where(x => game.State.Object(x.Item2)?.Zone != Zone.Graveyard).ToList();
            Assert.Single(exiled);
            drawn.Add(exiled[0].Item1);
        }
        Assert.Equal(2, drawn.Count);
    }
}
