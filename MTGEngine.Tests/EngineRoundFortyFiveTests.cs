using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-fifth engine round: reflexive triggers, "when you discard a card this way".</summary>
public sealed class EngineRoundFortyFiveTests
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

    [Fact]
    public void TheAncientOneTriggersOnTheDiscardItsOwnAbilityCauses()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        foreach (var land in new[] { "Island", "Island", "Swamp", "Swamp" })
            Put(game, Cards.Basic(land), 0);
        var ancient = Put(game, Cards.Named("The Ancient One"), 0);
        var card = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);

        // A discard that isn't "this way" doesn't trigger it.
        game.Discard(new PlayerId(0), card);
        game.CheckStateAndTriggers();
        Assert.DoesNotContain(game.Log, x => x is Triggered triggered && triggered.Item.Source == ancient);

        // (Nothing else in hand, and a bear to draw: the bear is what's discarded.)
        foreach (var held in game.State.Player(new PlayerId(0)).Hand.ToList())
            game.MoveToZone(held, Zone.Library);
        var drawn = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        game.MoveToZone(drawn, Zone.Library, new PlayerId(0), position: 0);

        // "{2}{u}{b}: draw a card, then discard a card. when you discard a card this way, target player mills cards equal to its mana value."
        var ability = game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().First(x => x.Source == ancient);
        game.Take(ability, new PlayerId(0));
        game.ResolveStack();

        Assert.Contains(game.Log.OfType<Discarded>(), x => x.Player == new PlayerId(0) && x.Card == drawn);
        // (What's done "when you do" is part of resolving the ability, with no trigger of its own in the log.)
        Assert.Equal(2, game.Log.OfType<Milled>().Count());
    }
}
