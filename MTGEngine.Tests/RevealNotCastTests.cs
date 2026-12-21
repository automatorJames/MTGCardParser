using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Treasure Keeper: "reveal cards from the top of your library until you reveal a nonland card with mana value 3 or less. you
/// may cast that card without paying its mana cost. put all revealed cards not cast this way on the bottom of your library in a
/// random order": the card found and not cast goes under with the rest.
/// </summary>
public sealed class RevealNotCastTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Declines : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Treasure_keeper_puts_a_card_it_didnt_cast_on_the_bottom()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new Declines(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            game.MoveToZone(id, zone, P0, position: zone == Zone.Library ? 0 : -1);
            return id;
        }
        var bear = Put(Cards.Vanilla("Bear", "{1}{G}", 2, 2), Zone.Library);
        Put(Cards.Basic("Forest"), Zone.Library);
        Put(Cards.Basic("Forest"), Zone.Library);
        var keeper = Put(Cards.Named("Treasure Keeper"), Zone.Battlefield);

        game.Destroy(keeper);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var library = game.State.Player(P0).Library;
        Assert.Equal(Zone.Library, game.State.Object(bear).Zone);
        Assert.Contains(bear, library.Skip(library.Count - 3));
    }
}
