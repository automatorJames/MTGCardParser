using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-third engine round: "you may cast … as though it had flash" on permanents, for the card itself, for your spells of a kind, and for any player's.</summary>
public sealed class EngineRoundThirtyThreeTests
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

    /// <summary>Player 0's combat step: neither player could cast a sorcery-speed spell.</summary>
    static Game InCombat()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.BeginCombat, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
        {
            Put(game, Cards.Basic("Forest"), 0);
            Put(game, Cards.Basic("Forest"), 1);
        }
        Assert.False(game.State.IsMainPhase);
        return game;
    }

    static bool Castable(Game game, ObjectId card, int player) =>
        game.LegalActions(new PlayerId(player)).OfType<CastSpell>().Any(x => x.Card == card);

    [Fact]
    public void VedalkenOrreryLetsItsControllerCastSpellsAtInstantSpeed()
    {
        var game = InCombat();
        var mine = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        Assert.False(Castable(game, mine, 0));

        Put(game, Cards.Named("Vedalken Orrery"), 0);

        Assert.True(Castable(game, mine, 0));
        Assert.False(Castable(game, theirs, 1));
        Assert.Contains(Cards.Named("Vedalken Orrery").Abilities, a => a is StaticAbility { Effect: CastAsThoughFlash });
    }

    [Fact]
    public void QuickSliverLetsAnyPlayerCastSliversAtInstantSpeed()
    {
        var game = InCombat();
        var theirSliver = Put(game, Cards.Named("Muscle Sliver"), 1, Zone.Hand);
        var theirBear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        Assert.False(Castable(game, theirSliver, 1));

        Put(game, Cards.Named("Quick Sliver"), 0);

        Assert.True(Castable(game, theirSliver, 1));
        Assert.False(Castable(game, theirBear, 1));
    }

    [Fact]
    public void AnAuraThatMayBeCastAsThoughItHadFlashHasFlash()
    {
        var armor = Cards.Named("Armor of Thorns");
        Assert.Contains("Flash", armor.Keywords);

        var game = InCombat();
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var card = Put(game, armor, 0, Zone.Hand);
        Assert.True(Castable(game, card, 0));
    }
}
