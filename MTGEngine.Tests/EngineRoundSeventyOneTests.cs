using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-first engine round: "if you would draw a card, … instead".</summary>
public sealed class EngineRoundSeventyOneTests
{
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

    static Game Started(string land, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void AStandingDrawReplacementDrawsTwoInstead()
    {
        // Thought Reflection: "if you would draw a card, draw two cards instead."
        var game = Started("Island");
        Put(game, Cards.Named("Thought Reflection"), 0);
        var hand = game.P0().Hand.Count;
        game.Draw(new PlayerId(0), 1);
        Assert.Equal(hand + 2, game.P0().Hand.Count);
        // The opponent's draws are untouched.
        var theirs = game.P1().Hand.Count;
        game.Draw(new PlayerId(1), 1);
        Assert.Equal(theirs + 1, game.P1().Hand.Count);
    }

    [Fact]
    public void AOneShotDrawReplacementStandsInOnce()
    {
        // Words of Worship: "{1}: the next time you would draw a card this turn, you gain 5 life instead."
        var game = Started("Plains");
        var words = Put(game, Cards.Named("Words of Worship"), 0);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == words), new PlayerId(0));
        game.ResolveStack();
        Assert.Single(game.State.DrawReplacementList);

        var hand = game.P0().Hand.Count;
        game.Draw(new PlayerId(0), 1);
        Assert.Equal(25, game.P0().Life);
        Assert.Equal(hand, game.P0().Hand.Count);
        Assert.Empty(game.State.DrawReplacementList);

        game.Draw(new PlayerId(0), 1);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(25, game.P0().Life);
    }
}
