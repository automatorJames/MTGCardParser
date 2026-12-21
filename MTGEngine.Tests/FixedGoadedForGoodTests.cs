using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "The token is goaded for the rest of the game": the goad doesn't end at the goading player's next turn (Balefang the Unslayable,
/// Life of the Party, Nettling Nuisance).
/// </summary>
public sealed class FixedGoadedForGoodTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static void Cast(Game game, string name, int lands)
    {
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static bool Goaded(Game game, ObjectId id) =>
        Filters.Matches(game.State, new ObjectFilter(Qualifiers: [new Qualifier("Goaded", false, "PermanentDesignation")]), game.State.Object(id), P0, null);

    [Fact]
    public void TheBaneslayerTokenStaysGoadedPastYourNextTurn()
    {
        var game = Started();

        Cast(game, "Balefang the Unslayable", 6);

        var angel = Assert.Single(game.State.Battlefield, x => x.Controller == P1 && x.IsToken);
        Assert.Equal("Baneslayer Angel", angel.Card.Name);
        Assert.True(angel.Tapped);
        Assert.True(Goaded(game, angel.Id));

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new TurnBegan(4, P1));

        Assert.True(Goaded(game, angel.Id));
    }

    [Fact]
    public void TheOpponentsCopyIsGoadedAndATokenCopyMakesNone()
    {
        var game = Started();

        Cast(game, "Life of the Party", 4);

        var copy = Assert.Single(game.State.Battlefield, x => x.Controller == P1 && x.IsToken);
        Assert.Equal("Life of the Party", copy.Card.Name);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new TurnBegan(3, P0));
        Assert.True(Goaded(game, copy.Id));
        // The copy entering under the opponent is a token: it makes no copy of its own.
        Assert.Single(game.State.Battlefield, x => x.IsToken);
    }
}
