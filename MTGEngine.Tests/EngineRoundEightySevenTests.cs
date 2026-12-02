using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-seventh engine round: discard triggers, revealed-card costs, optional unblocked damage, and x defined by the ability.</summary>
public sealed class EngineRoundEightySevenTests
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

    static List<CastSpell> Casts(Game game, ObjectId card) =>
        game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == card).ToList();

    [Fact]
    public void ADiscardTriggerReadsTheCardDiscarded()
    {
        // Waste Not: "whenever an opponent discards a creature card, create a 2/2 black zombie creature token. … a land card, add {B}{B}. … a noncreature, nonland card, draw a card."
        var game = Started("Swamp");
        Put(game, Cards.Named("Waste Not"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        game.Emit(new Discarded(new PlayerId(1), bear));
        game.MoveToZone(bear, Zone.Graveyard, new PlayerId(1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Zombie"));
        Assert.Single(game.Log.OfType<Triggered>());
    }

    [Fact]
    public void RevealingADragonAsACostIsRemembered()
    {
        // Draconic Roar: "as an additional cost, you may reveal a dragon card from your hand. … deals 3 damage to target creature. if you revealed a dragon card or controlled a dragon as you cast this spell, … deals 3 damage to that creature's controller."
        var game = Started("Mountain");
        Put(game, Cards.Vanilla("Drake", "{3}{R}", 3, 3, "Dragon"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var roar = Put(game, Cards.Named("Draconic Roar"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, roar)), new PlayerId(0));
        game.ResolveStack();

        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("RevealedCard"));
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void AnOptionalUnblockedAssignmentIsAStatic()
    {
        // Lone Wolf: "you may have this creature assign its combat damage as though it weren't blocked."
        var game = Started("Forest");
        var wolf = Put(game, Cards.Named("Lone Wolf"), 0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(wolf)).Has("AssignsDamageAsThoughUnblocked"));
    }

    [Fact]
    public void XDefinedByTheAbilityIsPaid()
    {
        // Bargaining Table: "{X}, {T}: draw a card. x is the number of cards in an opponent's hand."
        var game = Started("Island", 2);
        var table = Put(game, Cards.Named("Bargaining Table"), 0);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == table);

        Put(game, Cards.Basic("Island"), 0);
        var hand = game.P0().Hand.Count;
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == table), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }
}
