using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-fourth engine round: a choice among listed options, mana a land could produce, wishes.</summary>
public sealed class EngineRoundSeventyFourTests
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
    public void AnOptionChosenAsItEntersIsRecorded()
    {
        // Cloud Key: "as this artifact enters, choose artifact, creature, enchantment, instant, or sorcery."
        var game = Started("Island");
        var key = Put(game, Cards.Named("Cloud Key"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == key), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(key).Zone);
        Assert.Contains(game.State.Object(key).Chosen("CardType"), new[] { "Artifact", "Creature", "Enchantment", "Instant", "Sorcery" });
    }

    [Fact]
    public void ManaOfAnyTypeAnOpponentsLandCouldProduceGoesToTheActivator()
    {
        // Benthic Explorers: "{t}, untap a tapped land an opponent controls: add one mana of any type that land could produce."
        var game = Started("Island");
        var explorers = Put(game, Cards.Named("Benthic Explorers"), 0);
        var swamp = Put(game, Cards.Basic("Swamp"), 1);
        game.Emit(new Tapped(swamp));

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == explorers), new PlayerId(0));
        game.ResolveStack();
        Assert.False(game.State.Object(swamp).Tapped);
        Assert.Contains(game.Log, x => x is ManaAdded { Color: Color.Black } added && added.Player == new PlayerId(0));
    }

    [Fact]
    public void AWishFindsNothingOutsideTheGameAndIsExiled()
    {
        // Burning Wish: "you may reveal a sorcery card you own from outside the game and put it into your hand. Exile Burning Wish."
        var game = Started("Mountain");
        var wish = Put(game, Cards.Named("Burning Wish"), 0, Zone.Hand);
        var hand = game.P0().Hand.Count;
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == wish), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(wish).Zone);
        Assert.Equal(hand - 1, game.P0().Hand.Count);
    }
}
