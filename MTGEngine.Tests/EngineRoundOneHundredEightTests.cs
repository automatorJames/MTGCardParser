using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eight: the life of a "whenever you gain (or lose) life" event as the ability's amount,
/// "for each 1 life you lost", "that many plus one" and "x plus 1", the poison counters players have, and forage.
/// </summary>
public sealed class EngineRoundOneHundredEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static EffectContext Context(Game game, ObjectId? source) =>
        new(game, P0, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    [Fact]
    public void SanguineBondTakesAsMuchLifeAsWasGained()
    {
        // "Whenever you gain life, target opponent loses that much life."
        var game = Started();
        Put(game, Cards.Named("Sanguine Bond"), 0);
        var theirs = game.P1().Life;
        game.Emit(new LifeChanged(P0, 4, "test"));
        Settle(game);
        Assert.Equal(theirs - 4, game.P1().Life);
    }

    [Fact]
    public void LichsTombTakesAPermanentForEachLifeLost()
    {
        // "Whenever you lose life, sacrifice a permanent for each 1 life you lost."
        var game = Started();
        Put(game, Cards.Named("Lich's Tomb"), 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var before = game.BattlefieldOf(0).Count();
        game.Emit(new LifeChanged(P0, -2, "test"));
        Settle(game);
        Assert.Equal(before - 2, game.BattlefieldOf(0).Count());
    }

    [Fact]
    public void HeartwarmingRedemptionDrawsOneMoreThanWasDiscarded()
    {
        // "Discard all the cards in your hand, then draw that many cards plus one. You gain life equal to the number of cards in your hand."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var hand = game.P0().Hand.Count;
        var life = game.P0().Life;
        Assert.True(hand > 0);
        foreach (var effect in Cards.Named("Heartwarming Redemption").SpellEffects)
            Interpreter.Execute(effect, Context(game, null));
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(life + hand + 1, game.P0().Life);
    }

    [Fact]
    public void AnHavvaInnGainsOneMoreThanTheGreenCreatures()
    {
        // "You gain x plus 1 life, where x is the number of green creatures on the battlefield."
        var game = Started();
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1);
        var life = game.P0().Life;
        foreach (var effect in Cards.Named("An-Havva Inn").SpellEffects)
            Interpreter.Execute(effect, Context(game, null));
        Assert.Equal(life + 3, game.P0().Life);
    }

    [Fact]
    public void MycosynthFiendGrowsWithItsOpponentsPoison()
    {
        // "This creature gets +1/+1 for each poison counter your opponents have."
        var game = Started();
        var fiend = Put(game, Cards.Named("Mycosynth Fiend"), 0);
        var before = Power(game, fiend);
        game.Emit(new PoisonChanged(P1, 3));
        game.Emit(new PoisonChanged(P0, 5));
        Assert.Equal(before + 3, Power(game, fiend));
    }

    [Fact]
    public void BushyBodyguardForagesFromTheGraveyardAndGrows()
    {
        // "When this creature enters, you may forage. If you do, put two +1/+1 counters on it."
        var game = Started();
        var buried = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard)).ToList();
        var bodyguard = Put(game, Cards.Named("Bushy Bodyguard"), 0);
        Settle(game);
        Assert.All(buried, id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));
        Assert.Equal(2, game.State.Object(bodyguard).CountersOf("+1/+1"));
    }

    [Fact]
    public void BushyBodyguardWithNothingToForageDoesNotGrow()
    {
        var game = Started();
        var only = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var bodyguard = Put(game, Cards.Named("Bushy Bodyguard"), 0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(only).Zone);
        Assert.Equal(0, game.State.Object(bodyguard).CountersOf("+1/+1"));
    }

    [Fact]
    public void QuantumRiddlerAddsOneCardToADrawWhileItsControllersHandIsNearlyEmpty()
    {
        // "As long as you have one or fewer cards in hand, if you would draw one or more cards, you draw that many cards plus one instead."
        var game = Started();
        Put(game, Cards.Named("Quantum Riddler"), 0);
        Settle(game);
        foreach (var card in game.P0().Hand.ToList())
            game.Discard(P0, card);
        Assert.Empty(game.P0().Hand);

        game.Draw(P0, 2);
        Assert.Equal(3, game.P0().Hand.Count);
        // Three cards in hand: a draw is a draw.
        game.Draw(P0, 2);
        Assert.Equal(5, game.P0().Hand.Count);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Sanguine Bond", "Lich's Tomb", "Heartwarming Redemption", "An-Havva Inn", "Mycosynth Fiend", "Bushy Bodyguard", "Quantum Riddler", "Whispering Specter", "Cradle of Vitality", "False Cure", "Transcendence", "Phyrexian Swarmlord", "Corpseberry Cultivator", "Into the Night", "Crater's Claws" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
