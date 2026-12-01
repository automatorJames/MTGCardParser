using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-ninth engine round: "you're dealt damage", the chosen player, "if no one does", the first spell each turn, kicked spells, and "a spell was warped this turn".</summary>
public sealed class EngineRoundFiftyNineTests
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

    static Game Started(string land, IDecisionMaker first = null, IDecisionMaker second = null, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), first ?? new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void AngelheartVialCountsTheDamageYouWereDealt()
    {
        var game = Started("Plains");
        var vial = Put(game, Cards.Named("Angelheart Vial"), 0);

        // "Whenever you're dealt damage, you may put that many charge counters on this artifact."
        game.DealDamage(null, TargetRef.Of(new PlayerId(0)), 3, combat: false);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(3, game.State.Object(vial).CountersOf("charge"));

        game.DealDamage(null, TargetRef.Of(new PlayerId(1)), 2, combat: false);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(3, game.State.Object(vial).CountersOf("charge"));
    }

    [Fact]
    public void CursedRackShrinksTheChosenPlayersHand()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new PassiveAgent(), new PassiveAgent());
        // "As this artifact enters, choose an opponent. The chosen player's maximum hand size is four."
        var rack = Put(game, Cards.Named("Cursed Rack"), 0);
        Assert.Equal("1", game.State.Object(rack).Chosen("Player"));

        game.PlayTurn(new PlayerId(1));
        Assert.Equal(4, game.P1().Hand.Count);
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(7, game.P0().Hand.Count);
    }

    [Fact]
    public void BookBurningMillsWhenNoOneTakesTheDamage()
    {
        // Passive players never volunteer for the damage.
        var game = Started("Mountain", new PassiveAgent(), new PassiveAgent());
        var book = Put(game, Cards.Named("Book Burning"), 0, Zone.Hand);
        var libraries = game.P0().Library.Count + game.P1().Library.Count;

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == book), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(libraries - 6, game.P0().Library.Count + game.P1().Library.Count);

        // A greedy player says yes to everything, so takes the 6 and no one mills.
        game = Started("Mountain");
        book = Put(game, Cards.Named("Book Burning"), 0, Zone.Hand);
        libraries = game.P0().Library.Count + game.P1().Library.Count;
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == book), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(14, game.P0().Life);
        Assert.Equal(libraries, game.P0().Library.Count + game.P1().Library.Count);
    }

    [Fact]
    public void ConduitOfRuinMakesTheFirstCreatureSpellCheaper()
    {
        var game = Started("Forest", lands: 2);
        Put(game, Cards.Named("Conduit of Ruin"), 0);
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var second = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0, Zone.Hand);

        // "The first creature spell you cast each turn costs {2} less to cast": the first bear for {G}, the second for {1}{G} with one land left.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == first), new PlayerId(0));
        game.ResolveStack();
        Assert.Single(game.Log.OfType<TappedForMana>());
        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == second);
    }

    [Fact]
    public void LullmagesFamiliarSeesAKickedSpell()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Burst Lightning"), 1), (Cards.Basic("Mountain"), 10)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 1);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Named("Lullmage's Familiar"), 0);

        // The greedy player kicks Burst Lightning; "whenever you cast a kicked spell, you gain 2 life."
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(16, game.P1().Life);
        Assert.Equal(22, game.P0().Life);
    }

    [Fact]
    public void ChoraleOfTheVoidStaysOnlyIfSomethingLeftTheBattlefield()
    {
        var game = Started("Swamp");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var chorale = Put(game, Cards.Named("Chorale of the Void"), 0, attachTo: bear);
        var victim = Put(game, Cards.Vanilla("Victim", "{1}{G}", 2, 2), 1);

        // "At the beginning of your end step, sacrifice this aura unless a nonland permanent left the battlefield this turn or a spell was warped this turn."
        game.MoveToZone(victim, Zone.Graveyard);
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(chorale).Zone);

        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(0)));
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(chorale).Zone);
    }
}
