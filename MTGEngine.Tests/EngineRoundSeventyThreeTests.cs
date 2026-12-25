using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-third engine round: the starting life total, paid flash, a granted flashback cast for the mana cost.</summary>
public sealed class EngineRoundSeventyThreeTests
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
    public void TheStartingLifeTotalIsRestored()
    {
        // Resolute Archangel: "when this creature enters, if your life total is less than your starting life total, it becomes equal to your starting life total."
        var game = Started("Plains");
        game.ChangeLife(new PlayerId(0), -12, "test");
        Assert.Equal(8, game.P0().Life);
        Put(game, Cards.Named("Resolute Archangel"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void EachPlayerMayBeginWithALifeTotalOfTheirOwnAndIsRestoredToThat()
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20))], [new GreedyAgent(attacks: false), new PassiveAgent()], lives: [34, 20]);
        Assert.Equal((34, 20), (game.P0().Life, game.P1().Life));
        game.ChangeLife(new PlayerId(0), -12, "test");
        Put(game, Cards.Named("Resolute Archangel"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(34, game.P0().Life);
    }

    [Fact]
    public void PaidFlashCastsASorceryOnTheOpponentsTurnForTwoMore()
    {
        // Rout, {3}{W}{W}: "you may cast this spell as though it had flash if you pay {2} more to cast it."
        var game = Started("Plains", lands: 7);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var rout = Put(game, Cards.Named("Rout"), 0, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(1)));

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == rout), new PlayerId(0));
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("FlashExtra"));
        Assert.Equal(7, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void AGrantedFlashbackIsCastForTheManaCost()
    {
        // Recoup: "target sorcery card in your graveyard gains flashback until end of turn. The flashback cost is equal to its mana cost."
        var game = Started("Mountain", lands: 2);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var seconds = Put(game, Cards.Named("Back for Seconds"), 0, Zone.Graveyard);
        var recoup = Put(game, Cards.Named("Recoup"), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == seconds);

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == recoup), new PlayerId(0));
        game.ResolveStack();
        Assert.True(Characteristics.Of(game.State, game.State.Object(seconds)).HasKeyword("Flashback"));
        // Back for Seconds costs {2}{B}: three untapped Swamps pay its flashback, and it's exiled afterwards.
        var flashback = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == seconds);
        game.Take(flashback, new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(seconds).Zone);
    }
}
