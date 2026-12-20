using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "As long as this creature is enchanted by exactly one aura / exactly two auras / three or more auras, …" (Timber Paladin),
/// and a permanent entering with several kinds of counters: "this artifact enters with a +1/+1 counter, a flying counter, a
/// deathtouch counter, and a shield counter on it" (Agent's Toolkit).
/// </summary>
public sealed class StaticAuraCountAndCountersTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(0, 1, false, false)]
    [InlineData(1, 3, false, false)]
    [InlineData(2, 5, true, false)]
    [InlineData(3, 10, true, true)]
    [InlineData(4, 10, true, true)]
    public void Timber_paladin_grows_with_the_auras_on_it(int auras, int size, bool vigilance, bool trample)
    {
        var game = Started();
        var paladin = Put(game, Cards.Named("Timber Paladin"));
        foreach (var _ in Enumerable.Range(0, auras))
            game.Emit(new Attached(Put(game, Cards.Named("Pacifism")), paladin));

        var traits = Characteristics.Of(game.State, game.State.Object(paladin));
        Assert.Equal((size, size), (traits.Power, traits.Toughness));
        Assert.Equal(vigilance, traits.HasKeyword("Vigilance"));
        Assert.Equal(trample, traits.HasKeyword("Trample"));
    }

    [Fact]
    public void Agents_toolkit_enters_with_four_kinds_of_counters()
    {
        var game = Started();
        var toolkit = Put(game, Cards.Named("Agent's Toolkit"));

        var counters = game.State.Object(toolkit);
        Assert.Equal((1, 1, 1, 1), (counters.CountersOf("+1/+1"), counters.CountersOf("flying"), counters.CountersOf("deathtouch"), counters.CountersOf("shield")));
    }
}
