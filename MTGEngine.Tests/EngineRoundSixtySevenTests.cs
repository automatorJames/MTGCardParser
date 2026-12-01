using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-seventh engine round: a choice of costs, multikicker, and "for each time it was kicked".</summary>
public sealed class EngineRoundSixtySevenTests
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

    static Game Started(string land, IDecisionMaker second = null, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void AChoiceOfCostsIsPaidWithWhateverCanBePaid()
    {
        // "At the beginning of each player's upkeep, that player may pay {r}{r} or 2 life. If the player does, they gain control of this creature."
        var game = Started("Mountain", new GreedyAgent(attacks: false));
        var djinn = Put(game, Cards.Named("Emberwilde Djinn"), 0);

        // The greedy opponent has no red mana, so the only payable option is 2 life.
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Upkeep, new PlayerId(1)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(new PlayerId(1), game.State.Object(djinn).Controller);
    }

    [Fact]
    public void MultikickerIsPaidAsOftenAsTheManaAllows()
    {
        // Multikicker {2}; "this artifact enters with a charge counter on it for each time it was kicked": six lands pay the spell and three kicks.
        var game = Started("Mountain", lands: 6);
        var chalice = Put(game, Cards.Named("Everflowing Chalice"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == chalice), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(chalice).Zone);
        Assert.Equal(3, game.State.Object(chalice).CastWith.Count(x => x.StartsWith("Kicked")));
        Assert.Equal(3, game.State.Object(chalice).CountersOf("charge"));
    }

    [Fact]
    public void TokensForEachTimeKicked()
    {
        // Wolfbriar Elemental, {2}{g}{g} with multikicker {g}: six forests pay it and two kicks; "when this creature enters, create a 2/2 green wolf creature token for each time it was kicked."
        var game = Started("Forest", lands: 6);
        var elemental = Put(game, Cards.Named("Wolfbriar Elemental"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == elemental), new PlayerId(0));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Wolf")));
    }
}
