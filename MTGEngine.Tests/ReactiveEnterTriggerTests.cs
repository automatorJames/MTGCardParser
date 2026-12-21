namespace MTGEngine.Tests;

/// <summary>
/// Enter triggers written with shapes that work elsewhere: Rapid Augmenter's "whenever another creature you control enters,
/// if it wasn't cast, put a +1/+1 counter on this creature and this creature can't be blocked this turn", and Jaws of
/// Defeat's "target opponent loses life equal to the difference between that creature's power and its toughness".
/// </summary>
public sealed class ReactiveEnterTriggerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Rapid_augmenter_grows_only_for_a_creature_that_wasnt_cast(bool cast, int counters)
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var augmenter = Put(game, Cards.Named("Rapid Augmenter"));
        Settle(game);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), cast ? Zone.Hand : Zone.Battlefield);
        if (cast)
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(counters, game.State.Object(augmenter).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(2, 2, 20)]
    [InlineData(1, 4, 17)]
    [InlineData(5, 1, 16)]
    public void Jaws_of_defeat_drains_the_gap_between_power_and_toughness(int power, int toughness, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Jaws of Defeat"));
        Settle(game);
        Put(game, Cards.Vanilla("Beast", "{1}{G}", power, toughness));
        Settle(game);
        Assert.Equal(life, game.State.Player(P1).Life);
    }
}
