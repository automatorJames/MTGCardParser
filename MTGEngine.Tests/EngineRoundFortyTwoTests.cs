using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-second engine round: "whenever you expend 4" and "when the last counter is removed from this".</summary>
public sealed class EngineRoundFortyTwoTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0);
        return game;
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == card), new PlayerId(0));
        game.ResolveStack();
    }

    [Fact]
    public void ExpendFourTriggersAsTheFourthManaIsSpent()
    {
        var game = Started();
        var duo = Put(game, Cards.Named("Bakersbane Duo"), 0);
        var power = Characteristics.Of(game.State, game.State.Object(duo)).Power;
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var second = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0, Zone.Hand);

        Cast(game, first);
        Assert.Equal(2, game.P0().ManaSpentOnSpellsThisTurn);
        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(duo)).Power);

        // The fourth mana: "whenever you expend 4, this creature gets +1/+1 until end of turn."
        Cast(game, second);
        Assert.Equal(4, game.P0().ManaSpentOnSpellsThisTurn);
        Assert.Equal(power + 1, Characteristics.Of(game.State, game.State.Object(duo)).Power);

        // Not again this turn.
        var third = Put(game, Cards.Vanilla("Third Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        Cast(game, third);
        Assert.Equal(power + 1, Characteristics.Of(game.State, game.State.Object(duo)).Power);
    }

    [Fact]
    public void TheLastOreCounterRemovedDestroysTheLand()
    {
        var game = Started();
        var land = Put(game, Cards.Basic("Plains"), 1);
        var mine = Put(game, Cards.Named("Orcish Mine"), 0, attachTo: land);
        Assert.Equal(3, game.State.Object(mine).CountersOf("ore"));

        game.Emit(new CountersChanged(mine, "ore", -1));
        game.Emit(new CountersChanged(mine, "ore", -1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(land).Zone);

        // "When the last ore counter is removed from this aura, destroy enchanted land and this aura deals 2 damage to that land's controller."
        game.Emit(new CountersChanged(mine, "ore", -1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(land).Zone);
        Assert.Equal(18, game.P1().Life);
    }
}
