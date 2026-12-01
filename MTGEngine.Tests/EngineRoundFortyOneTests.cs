using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-first engine round: curses, auras that enchant a player.</summary>
public sealed class EngineRoundFortyOneTests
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Island"), 0);
        return game;
    }

    static ObjectId CastCurse(Game game, string name)
    {
        var curse = Put(game, Cards.Named(name), 0, Zone.Hand);
        var cast = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == curse);
        game.Take(cast, new PlayerId(0));
        // The greedy caster aims it at the opponent.
        Assert.Equal(TargetRef.Of(new PlayerId(1)), Assert.Single(game.State.Stack).Targets[0]);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        return curse;
    }

    [Fact]
    public void ACurseEnchantsAPlayerAndStays()
    {
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var mine = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2), 0);

        var curse = CastCurse(game, "Curse of Death's Hold");

        var aura = game.State.Object(curse);
        Assert.Equal(Zone.Battlefield, aura.Zone);
        Assert.Equal(new PlayerId(1), aura.AttachedToPlayer);
        Assert.Null(aura.AttachedTo);
        // "Creatures enchanted player controls get -1/-1."
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(bear)).Power);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(mine)).Power);
    }

    [Fact]
    public void ACurseTriggersAtTheEnchantedPlayersUpkeep()
    {
        var game = Started();
        CastCurse(game, "Curse of the Bloody Tome");

        // "At the beginning of enchanted player's upkeep, that player mills two cards."
        game.PlayTurn(new PlayerId(1));
        Assert.Equal(2, game.P1().Graveyard.Count);
        Assert.Empty(game.P0().Graveyard);

        game.PlayTurn(new PlayerId(0));
        Assert.Equal(2, game.P1().Graveyard.Count);
    }
}
