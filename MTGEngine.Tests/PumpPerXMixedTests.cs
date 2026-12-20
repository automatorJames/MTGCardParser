using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Equipped creature gets +x/+1, where x is the number of artifacts you control" (Cranial Ram): +1/+0 for each artifact, and +0/+1.</summary>
public sealed class PumpPerXMixedTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    [Fact]
    public void Cranial_ram_counts_artifacts_for_power_and_adds_one_toughness()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 7);
        var bear = Put(game, Cards.Named("Grizzly Bears"));
        var ram = Put(game, Cards.Named("Cranial Ram"));
        Put(game, Cards.Basic("Mountain") with { Name = "Trinket", Types = ["Artifact"] });
        game.Emit(new Attached(ram, bear));

        var stats = Characteristics.Of(game.State, game.State.Object(bear));

        Assert.Equal(4, stats.Power);
        Assert.Equal(3, stats.Toughness);
    }
}
