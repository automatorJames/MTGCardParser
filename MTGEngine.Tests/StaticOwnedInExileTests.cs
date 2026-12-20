using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Umbris gets +1/+1 for each card your opponents own in exile" (Umbris, Fear Manifest): cards counted by owner and zone after "for each".</summary>
public sealed class StaticOwnedInExileTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, zone, owner);
        return id;
    }

    [Fact]
    public void Umbris_counts_only_the_opponents_exiled_cards()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var umbris = Put(game, Cards.Named("Umbris, Fear Manifest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P1, Zone.Exile);
        Put(game, Cards.Basic("Island"), P1, Zone.Exile);
        Put(game, Cards.Basic("Island"), P0, Zone.Exile);
        Put(game, Cards.Basic("Island"), P1, Zone.Graveyard);

        var traits = Characteristics.Of(game.State, game.State.Object(umbris));
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
    }
}
