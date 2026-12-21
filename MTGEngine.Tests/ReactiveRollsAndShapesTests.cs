namespace MTGEngine.Tests;

/// <summary>
/// Attack and damage triggers written with shapes that work elsewhere: Wasp, Shrinking Savior ("then draw a card for each
/// creature with power less than 0"), Velukan Dragon ("where x is the result minus 1"), Goblin Traprunner ("for each flip you
/// win, create … tapped and attacking"), Razorfield Ripper ("where x is the amount of {e} you have"), Shadow Puppeteers ("a red
/// dragon with base power and toughness 4/4 in addition to its other colors and types"), Unruly Krasis and Molten Lavamancer
/// ("during your turn … this ability triggers only once each turn").
/// </summary>
public sealed class ReactiveRollsAndShapesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Theirs : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value) is { } aimed
                    && (aimed.Controller == P1 || aimed.Card.Name == "Elk")).Take(1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), new Theirs(), new Theirs(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var who = owner ?? P0;
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, who);
        game.Emit(new SummoningSicknessCleared(who));
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Attack(Game game, ObjectId attacker)
    {
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P1))));
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Hand(Game game) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);

    [Theory]
    [InlineData(2, 1)] // the 2-power bear drops below 0
    [InlineData(4, 0)]
    public void Wasp_shrinks_a_creature_and_draws_for_each_below_zero(int power, int drawn)
    {
        var game = Started();
        var wasp = Put(game, Cards.Named("Wasp, Shrinking Savior"));
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", power, 2), P1);
        Settle(game);
        var hand = Hand(game);
        Attack(game, wasp);
        Assert.Equal(power - 3, Traits(game, theirs).Power);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Velukan_dragon_gets_the_roll_less_one()
    {
        var game = Started();
        var dragon = Put(game, Cards.Named("Velukan Dragon"));
        Settle(game);
        var power = Traits(game, dragon).Power;
        Attack(game, dragon);
        Assert.InRange(game.LastDieRoll, 1, 6);
        Assert.Equal(power + game.LastDieRoll - 1, Traits(game, dragon).Power);
    }

    [Fact]
    public void Goblin_traprunner_makes_an_attacking_goblin_per_flip_won()
    {
        var game = Started();
        var runner = Put(game, Cards.Named("Goblin Traprunner"));
        Settle(game);
        Attack(game, runner);
        var goblins = game.BattlefieldOf(0).Where(x => x.IsToken && x.Card.Subtypes.Contains("Goblin")).ToList();
        Assert.InRange(game.FlipsWon, 0, 3);
        Assert.Equal(game.FlipsWon, goblins.Count);
        Assert.All(goblins, x => Assert.True(x.Tapped && x.Attacking));
    }

    [Fact]
    public void Razorfield_ripper_grows_by_all_your_energy()
    {
        var game = Started();
        var ripper = Put(game, Cards.Named("Razorfield Ripper"));
        game.Emit(new EnergyChanged(P0, 2));
        Settle(game);
        var power = Traits(game, ripper).Power;
        Attack(game, ripper);
        Assert.Equal(3, game.P0().Energy);
        Assert.Equal(power + 3, Traits(game, ripper).Power);
    }

    [Fact]
    public void Shadow_puppeteers_makes_a_flier_a_red_4_4_dragon_keeping_its_types()
    {
        var game = Started();
        Put(game, Cards.Named("Shadow Puppeteers"));
        Settle(game);
        var faerie = game.BattlefieldOf(0).First(x => x.IsToken && x.Card.Subtypes.Contains("Faerie")).Id;
        Attack(game, faerie);
        var traits = Traits(game, faerie);
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.Contains("Dragon", traits.Subtypes);
        Assert.Contains("Faerie", traits.Subtypes);
        Assert.Contains(Color.Red, traits.Colors);
        Assert.Contains(Color.Black, traits.Colors);
    }

    [Fact]
    public void Unruly_krasis_sets_another_creatures_base_stats_to_its_power()
    {
        var game = Started();
        var krasis = Put(game, Cards.Named("Unruly Krasis"));
        var elk = Put(game, Cards.Vanilla("Elk", "{1}{G}", 1, 1));
        game.Emit(new CountersChanged(elk, "+1/+1", 1));
        Settle(game);
        var power = Traits(game, krasis).Power;
        Attack(game, krasis);
        Assert.Equal((power + 1, power + 1), (Traits(game, elk).Power, Traits(game, elk).Toughness));
    }

    [Fact]
    public void Molten_lavamancer_makes_one_elemental_on_your_turn()
    {
        var game = Started();
        var lavamancer = Put(game, Cards.Named("Molten Lavamancer"));
        Settle(game);
        game.Emit(new DamageDealt(lavamancer, TargetRef.Of(P1), 1, false));
        Settle(game);
        game.Emit(new DamageDealt(lavamancer, TargetRef.Of(P1), 1, false));
        Settle(game);
        game.Emit(new DamageDealt(lavamancer, TargetRef.Of(P1), 1, true)); // combat damage doesn't count
        Settle(game);
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Elemental")));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new DamageDealt(lavamancer, TargetRef.Of(P1), 1, false));
        Settle(game);
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Elemental")));
    }
}
