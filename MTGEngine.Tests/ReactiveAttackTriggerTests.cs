namespace MTGEngine.Tests;

/// <summary>
/// Attack triggers written with shapes that work elsewhere: Aragorn and Arwen, Wed ("put a +1/+1 counter on each other
/// creature you control. you gain 1 life for each other creature you control"), Cloud, Ex-SOLDIER ("draw a card for each
/// equipped attacking creature you control. then if cloud has power 7 or greater, create two treasure tokens") and Dogmeat,
/// Ever Loyal ("whenever a creature you control that's enchanted or equipped attacks, create a junk token").
/// </summary>
public sealed class ReactiveAttackTriggerTests
{
    static readonly PlayerId P0 = new(0);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static int Hand(Game game) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);

    [Fact]
    public void Aragorn_and_arwen_grow_the_others_and_gain_life_for_them()
    {
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        var pair = Put(game, Cards.Named("Aragorn and Arwen, Wed"));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(pair).CountersOf("+1/+1"));
        var elk = Put(game, Cards.Vanilla("Elk", "{1}{G}", 2, 2));
        var life = game.P0().Life;
        Attack(game, pair);
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(elk).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(pair).CountersOf("+1/+1"));
        Assert.Equal(life + 2, game.P0().Life);
    }

    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 1)]
    [InlineData(false, 3, 0)] // 7 power: treasures, no draw without equipment
    public void Cloud_draws_for_equipped_attackers_and_makes_treasure_at_power_seven(bool equipped, int counters, int drawn)
    {
        var game = Started();
        var cloud = Put(game, Cards.Named("Cloud, Ex-SOLDIER"));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        if (equipped)
            Put(game, Cards.Named("Bonesplitter"), cloud);
        if (counters > 0)
            game.Emit(new CountersChanged(cloud, "+1/+1", counters));
        var power = Characteristics.Of(game.State, game.State.Object(cloud)).Power;
        var hand = Hand(game);
        Attack(game, cloud);
        Assert.Equal(hand + drawn, Hand(game));
        Assert.Equal(power >= 7 ? 2 : 0, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Treasure")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Dogmeat_makes_junk_when_an_equipped_creature_attacks(bool equipped, int junk)
    {
        var game = Started();
        Put(game, Cards.Named("Dogmeat, Ever Loyal"));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        if (equipped)
            Put(game, Cards.Named("Bonesplitter"), bear);
        Attack(game, bear);
        Assert.Equal(junk, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Junk")));
    }
}
