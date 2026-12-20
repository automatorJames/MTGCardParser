using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Six-word flavor words: "the will of the hive mind — other creatures you control with counters on them have flying and haste" (Winged Hive Tyrant) reads as the ability under it.</summary>
public sealed class StaticFlavorWordTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Winged_hive_tyrant_gives_flying_to_creatures_with_counters(bool counter)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Winged Hive Tyrant"));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        if (counter)
            game.Emit(new CountersChanged(bear, "+1/+1", 1));

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(counter, traits.HasKeyword("Flying"));
        Assert.Equal(counter, traits.HasKeyword("Haste"));
    }
}
