using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-fourth engine round: attack and block taxes ("can't attack you unless their controller pays {2} for each", "can't attack unless you sacrifice a land", "can't block … unless you pay {1}").</summary>
public sealed class EngineRoundThirtyFourTests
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

    /// <summary>Player 0 attacks with everything and pays whatever is asked; player 1 blocks when it can and pays too.</summary>
    static Game Started() =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(attacks: false, blocks: true), 0);

    [Fact]
    public void PropagandaTaxesEachAttackerAndTheAttackerPaysForAsManyAsItCan()
    {
        var game = Started();
        Put(game, Cards.Named("Propaganda"), 1);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var second = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0);

        game.PlayTurn(new PlayerId(0));

        // {2} for each attacker, three lands: one attacker is paid for, the other stays home.
        var declared = Assert.Single(game.Log.OfType<AttackersDeclared>());
        Assert.Single(declared.Attackers);
        Assert.Contains(declared.Attackers[0], new[] { first, second });
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(2, game.Log.OfType<TappedForMana>().Count());
    }

    [Fact]
    public void PropagandaDoesntTaxAttacksOnOtherPlayersOrWithoutTheEnchantment()
    {
        var game = Started();
        Put(game, Cards.Named("Propaganda"), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        game.PlayTurn(new PlayerId(0));

        Assert.Single(Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers);
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void ExaltedDragonAttacksOnlyIfALandIsSacrificed()
    {
        var game = Started();
        var dragon = Put(game, Cards.Named("Exalted Dragon"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Assert.Contains(Cards.Named("Exalted Dragon").Abilities, a => a is StaticAbility { Effect: UnlessPaid { Effect: CombatRestriction } });

        game.PlayTurn(new PlayerId(0));

        Assert.Equal(Zone.Graveyard, game.State.Object(forest).Zone);
        Assert.Equal([dragon], Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers);
        Assert.Equal(15, game.P1().Life);

        // With no land to sacrifice it can't attack.
        var alone = Started();
        Put(alone, Cards.Named("Exalted Dragon"), 0);
        alone.PlayTurn(new PlayerId(0));
        Assert.Empty(alone.Log.OfType<AttackersDeclared>());
        Assert.Equal(20, alone.P1().Life);
    }

    [Fact]
    public void HipparionBlocksABigCreatureOnlyForOneMana()
    {
        var game = Started();
        var hipparion = Put(game, Cards.Named("Hipparion"), 1);
        var plains = Put(game, Cards.Basic("Plains"), 1);
        var attacker = Put(game, Cards.Vanilla("Brute", "{2}{G}", 3, 3), 0);

        game.PlayTurn(new PlayerId(0));

        var blocks = Assert.Single(game.Log.OfType<BlockersDeclared>());
        Assert.Equal(attacker, Assert.Single(blocks.Blocks, x => x.Blocker == hipparion).Attacker);
        Assert.Contains(game.Log.OfType<TappedForMana>(), x => x.Object == plains);
        Assert.Equal(20, game.P1().Life);

        // Without the mana it can't block the brute.
        var broke = Started();
        Put(broke, Cards.Named("Hipparion"), 1);
        Put(broke, Cards.Vanilla("Brute", "{2}{G}", 3, 3), 0);
        broke.PlayTurn(new PlayerId(0));
        Assert.Empty(Assert.Single(broke.Log.OfType<BlockersDeclared>()).Blocks);
        Assert.Equal(17, broke.P1().Life);
    }
}
