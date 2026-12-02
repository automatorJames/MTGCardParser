using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninetieth engine round: repeatable payments, free casts from the hand a permanent allows, and "except it has this ability".</summary>
public sealed class EngineRoundNinetyTests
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
    public void ACostPaidAnyNumberOfTimesCountsThePayments()
    {
        // Intrepid Adversary: "when this creature enters, you may pay {1}{W} any number of times. when you pay this cost one or more times, put that many valor counters on this creature."
        var game = Started("Plains", 5);
        var adversary = Put(game, Cards.Named("Intrepid Adversary"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // The greedy player pays while it can: twice with five plains.
        Assert.Equal(2, game.State.Object(adversary).CountersOf("valor"));
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void APermanentThatLetsYouCastFromHandFreeOffersTheCast()
    {
        // Omniscience: "you may cast spells from your hand without paying their mana costs."
        var game = Started("Island", 0);
        var colossus = Put(game, Cards.Vanilla("Colossus", "{6}", 6, 6), 0, Zone.Hand);
        Assert.Empty(Casts(game, colossus));

        Put(game, Cards.Named("Omniscience"), 0);
        var cast = Assert.Single(Casts(game, colossus));
        Assert.True(cast.Free);
        game.Take(cast, new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(colossus).Zone);
    }

    [Fact]
    public void ACopyExceptItHasThisAbilityKeepsTheCopyingAbility()
    {
        // Mizzium Transreliquat: "{1}{U}{R}: this artifact becomes a copy of target artifact, except it has this ability."
        var game = Started("Island", 3);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var reliquat = Put(game, Cards.Named("Mizzium Transreliquat"), 0);
        Put(game, Cards.Named("Cloud Key"), 1);
        // Its second ability ({3}{U}{R}, for good) is the one the lowering gives the exception to.
        game.Take(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().Where(x => x.Source == reliquat).OrderBy(x => x.Index).Last(), new PlayerId(0));
        game.ResolveStack();

        var copied = game.State.Object(reliquat);
        Assert.Equal("Cloud Key", copied.Card.Name);
        Assert.Contains(Characteristics.AbilitiesOf(game.State, copied), a => a is ActivatedAbility { Effect: BecomeCopy });
    }
}
