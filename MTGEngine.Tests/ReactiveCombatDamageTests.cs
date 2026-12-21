namespace MTGEngine.Tests;

/// <summary>
/// Combat-damage, enter, face-up and dies triggers with one-off conditions: Marcus, Mutant Mayor ("draw a card if that
/// creature has a +1/+1 counter on it. if it doesn't, put a +1/+1 counter on it"), Raphael, Tag Team Tough (first time each
/// turn), Fell Shepherd, Ms. Marvel, Elastic Ally ("with power greater than its base power … triggers only once each turn"),
/// Hexplate Wallbreaker ("if it's the first combat phase of the turn"), Shelinda, Yevon Acolyte, Experiment Twelve and
/// Jason Bright, Glowing Prophet ("if its power was different from its base power").
/// </summary>
public sealed class ReactiveCombatDamageTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), new Yes(), new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, P0, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Hit(Game game, ObjectId attacker)
    {
        game.Emit(new DamageDealt(attacker, TargetRef.Of(P1), 1, true));
        Settle(game);
    }

    static int Hand(Game game) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);

    static CardDefinition Bear(params string[] subtypes) => Cards.Vanilla("Bear", "{1}{G}", 2, 2, subtypes);

    [Fact]
    public void Marcus_counters_a_bare_creature_and_draws_for_one_with_a_counter()
    {
        var game = Started();
        Put(game, Cards.Named("Marcus, Mutant Mayor"));
        var bear = Put(game, Bear());
        Settle(game);
        var hand = Hand(game);
        Hit(game, bear);
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(hand, Hand(game));
        Hit(game, bear);
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Raphael_untaps_the_attackers_the_first_time_each_turn()
    {
        var game = Started();
        var raphael = Put(game, Cards.Named("Raphael, Tag Team Tough"));
        var bear = Put(game, Bear());
        var idle = Put(game, Bear());
        Settle(game);
        game.Emit(new AttackersDeclared(P0, [raphael, bear]));
        Settle(game);
        game.Tap(bear);
        game.Tap(idle);
        Hit(game, raphael);
        Assert.True(game.State.Object(idle).Tapped); // not attacking
        Assert.False(game.State.Object(bear).Tapped);
        game.Tap(bear);
        Hit(game, raphael);
        Assert.True(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void Fell_shepherd_returns_only_the_creatures_that_died_this_turn()
    {
        var game = Started();
        var shepherd = Put(game, Cards.Named("Fell Shepherd"));
        var dead = Put(game, Bear());
        var old = Put(game, Bear(), Zone.Graveyard);
        Settle(game);
        game.Destroy(dead);
        Settle(game);
        Hit(game, shepherd);
        Assert.Equal(Zone.Hand, game.State.Object(dead).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(old).Zone);
    }

    [Fact]
    public void Ms_marvel_draws_once_a_turn_for_a_pumped_creature()
    {
        var game = Started();
        Put(game, Cards.Named("Ms. Marvel, Elastic Ally"));
        Settle(game); // her own +2/+0 goes on her, the only creature yet
        var bear = Put(game, Bear());
        var pumped = Put(game, Bear());
        game.Emit(new CountersChanged(pumped, "+1/+1", 1));
        Settle(game);
        var hand = Hand(game);
        Hit(game, bear);
        Assert.Equal(hand, Hand(game));
        Hit(game, pumped);
        Assert.Equal(hand + 1, Hand(game));
        Hit(game, pumped);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 0)] // as big as Shelinda: the counter goes on her
    public void Shelinda_counters_the_smaller_newcomer_or_herself(int power, int onNewcomer)
    {
        var game = Started();
        var shelinda = Put(game, Cards.Named("Shelinda, Yevon Acolyte"));
        Settle(game);
        var newcomer = Put(game, Cards.Vanilla("Newcomer", "{1}{G}", power, 3));
        Settle(game);
        Assert.Equal(onNewcomer, game.State.Object(newcomer).CountersOf("+1/+1"));
        Assert.Equal(1 - onNewcomer, game.State.Object(shelinda).CountersOf("+1/+1"));
    }

    [Fact]
    public void Experiment_twelve_counters_a_creature_turned_face_up_by_its_power()
    {
        var game = Started();
        Put(game, Cards.Named("Experiment Twelve"));
        Settle(game);
        var ox = Put(game, Cards.Vanilla("Ox", "{3}{G}", 3, 5), Zone.Library);
        game.Manifest(ox, P0);
        game.TurnUp(ox, pay: false);
        Settle(game);
        Assert.Equal(3, game.State.Object(ox).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData("Zombie", 1, 1)]
    [InlineData("Zombie", 0, 0)]
    [InlineData("Bear", 1, 0)]
    public void Jason_bright_draws_for_a_zombie_whose_power_was_changed(string type, int counters, int drawn)
    {
        var game = Started();
        Put(game, Cards.Named("Jason Bright, Glowing Prophet"));
        var dying = Put(game, Bear(type));
        if (counters > 0)
            game.Emit(new CountersChanged(dying, "+1/+1", counters));
        Settle(game);
        var hand = Hand(game);
        game.Destroy(dying);
        Settle(game);
        Assert.Equal(hand + drawn, Hand(game));
    }
}
