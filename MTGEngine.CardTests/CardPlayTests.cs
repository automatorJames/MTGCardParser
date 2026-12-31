namespace MTGEngine.CardTests;

/// <summary>Plays of the helpers themselves: a cast, a combat run by the engine, and what it refuses.</summary>
public sealed class CardPlayTests : CardPlay
{
    [Fact]
    public void A_spell_is_cast_from_the_hand_and_resolves()
    {
        var game = Start(new Do("P1"));
        var bolt = Cast(game, "Lightning Bolt");
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, bolt)));
    }

    [Theory]
    [InlineData("Serra Angel", 16, Zone.Battlefield)]
    [InlineData("Test Bear", 20, Zone.Graveyard)]
    public void A_fight_is_the_engines_own_so_a_flier_cant_be_blocked_by_a_bear(string attacker, int life, Zone zone)
    {
        var game = Start();
        var mine = attacker == "Test Bear" ? Put(game, Bear, P0) : Put(game, attacker);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((life, zone), (Life(game, P1), In(game, mine)));
    }

    /// <summary>The shared decision maker picks an ability on the stack too.</summary>
    [Fact]
    public void An_ability_on_the_stack_can_be_a_target()
    {
        var game = Start();
        var elf = Put(game, "Prodigal Sorcerer", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(Abilities(game, elf, P1).First(), P1);
        Cast(game, "Stifle");
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
    }
}
