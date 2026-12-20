using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>A qualified landwalk granted as a buff: "equipped creature gets +2/+0 and has artifact landwalk" (Vectis Gloves), unblockable while the defender controls an artifact land.</summary>
public sealed class StaticQualifiedLandwalkTests
{
    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vectis_gloves_walk_past_a_defender_with_an_artifact_land(bool artifactLand)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(blocks: true), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        game.Emit(new Attached(Put(game, Cards.Named("Vectis Gloves"), 0), bear));
        Put(game, artifactLand ? Cards.Named("Seat of the Synod") : Cards.Basic("Plains"), 1);
        Put(game, Cards.Vanilla("Wall", "{3}{W}", 0, 8), 1);

        game.PlayTurn(new PlayerId(0));

        Assert.Contains(game.Log, x => x is AttackersDeclared declared && declared.Attackers.Contains(bear));
        Assert.Equal(!artifactLand, game.Log.Any(x => x is BlockersDeclared declared && declared.Blocks.Any(b => b.Attacker == bear)));
    }
}
