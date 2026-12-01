using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-second engine round: cards into an opponent's graveyard, "unless an opponent was dealt damage this turn", "if this is on the battlefield", end the turn, recover, exile until this leaves, conditional flash.</summary>
public sealed class EngineRoundSixtyTwoTests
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

    static Game Started(string land, IDecisionMaker first = null, IDecisionMaker second = null, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), first ?? new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void CompostDrawsWhenABlackCardReachesAnOpponentsGraveyard()
    {
        var game = Started("Forest");
        Put(game, Cards.Named("Compost"), 0);
        var hand = game.P0().Hand.Count;
        var black = Put(game, Cards.Vanilla("Rat", "{1}{B}", 2, 2), 1);
        var green = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var mine = Put(game, Cards.Vanilla("My Rat", "{1}{B}", 2, 2), 0);

        game.MoveToZone(black, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);

        game.MoveToZone(green, Zone.Graveyard);
        game.MoveToZone(mine, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void AntagonismSparesAPlayerWhoseOpponentWasHurt()
    {
        var game = Started("Mountain");
        Put(game, Cards.Named("Antagonism"), 0);

        // At the opponent's end step: none of their opponents was dealt damage, so they take 2.
        game.Emit(new StepBegan(Step.End, new PlayerId(1)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(18, game.P1().Life);

        // Next turn you were dealt damage, so the opponent is spared.
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.DealDamage(null, TargetRef.Of(new PlayerId(0)), 1, combat: false);
        game.Emit(new StepBegan(Step.End, new PlayerId(1)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void MyrServitorReturnsItsNamesakesIfItIsOnTheBattlefield()
    {
        var game = Started("Plains");
        Put(game, Cards.Named("Myr Servitor"), 0);
        var fallen = Put(game, Cards.Named("Myr Servitor"), 0, Zone.Graveyard);

        game.Emit(new StepBegan(Step.Upkeep, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(fallen).Zone);
    }

    [Fact]
    public void GloriousEndEndsTheTurnAndLosesTheGameNextEndStep()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Glorious End"), 1), (Cards.Basic("Mountain"), 10)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new PassiveAgent(), 1);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var end = game.P0().Hand[0];
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        // The greedy player casts it in the first main phase: the stack is exiled and the turn skips to cleanup, so the bear never attacks.
        var before = game.Log.Count;
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(Zone.Exile, game.State.Object(end).Zone);
        Assert.DoesNotContain(game.Log.Skip(before), x => x is StepBegan { Step: Step.DeclareAttackers });
        Assert.Equal(20, game.P1().Life);

        // "At the beginning of your next end step, you lose the game."
        game.PlayTurn(new PlayerId(1));
        game.PlayTurn(new PlayerId(0));
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void RecoverReturnsTheCardWhenPaidAndExilesItOtherwise()
    {
        var game = Started("Island");
        var controvert = Put(game, Cards.Named("Controvert"), 0, Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        // A creature dies: "you may pay {2}{U}{U}. If you do, return this card from your graveyard to your hand."
        game.MoveToZone(bear, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(controvert).Zone);

        // Without the mana it's exiled instead.
        var broke = Started("Island", lands: 0);
        var second = Put(broke, Cards.Named("Controvert"), 0, Zone.Graveyard);
        var other = Put(broke, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        broke.MoveToZone(other, Zone.Graveyard);
        broke.CheckStateAndTriggers();
        broke.ResolveStack();
        Assert.Equal(Zone.Exile, broke.State.Object(second).Zone);
    }

    [Fact]
    public void HixusExilesTheAttackerUntilHeLeaves()
    {
        var game = Started("Plains");
        var hixus = Put(game, Cards.Named("Hixus, Prison Warden"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "Whenever a creature deals combat damage to you, if Hixus entered this turn, exile that creature until Hixus leaves the battlefield."
        game.DealDamage(bear, TargetRef.Of(new PlayerId(0)), 2, combat: true);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);

        game.MoveToZone(hixus, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void HungeringYetiHasFlashOnlyWithAGreenOrBluePermanent()
    {
        var game = Started("Mountain", lands: 5);
        var yeti = Put(game, Cards.Named("Hungering Yeti"), 0, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(1)));

        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == yeti);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.Contains(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == yeti);
    }
}
