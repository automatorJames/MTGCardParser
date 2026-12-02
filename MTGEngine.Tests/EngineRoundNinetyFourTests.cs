using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The ninety-fourth engine round: banding.</summary>
public sealed class EngineRoundNinetyFourTests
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

    [Fact]
    public void ABandIsBlockedAsAGroupAndItsControllerAssignsTheBlockersDamage()
    {
        // Benalish Hero, a 1/1 with banding, attacks with a 5/5 giant; the defender's 3/3 ogre blocks the hero, so it blocks the band.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(blocks: true), 0);
        var hero = Put(game, Cards.Named("Benalish Hero"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 5, 5), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        game.PlayTurn(new PlayerId(0));

        var band = Assert.Single(game.Log.OfType<BandFormed>()).Members;
        Assert.Contains(hero, band);
        Assert.Contains(giant, band);
        var blocks = Assert.Single(game.Log.OfType<BlockersDeclared>()).Blocks;
        Assert.Contains((ogre, hero), blocks);
        Assert.Contains((ogre, giant), blocks);

        // The ogre took the whole band's damage and died; its own damage went to one band member, chosen by the attacking player.
        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.Single(game.Log.OfType<DamageDealt>(), x => x.Source == ogre && x.Combat);
        Assert.Equal(20, game.P1().Life);
    }
}
