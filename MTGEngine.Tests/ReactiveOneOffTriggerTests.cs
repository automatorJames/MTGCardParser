namespace MTGEngine.Tests;

/// <summary>
/// One-off triggers written with shapes that work elsewhere: Andúril, Flame of the West ("if that creature is legendary,
/// instead create two of those tokens that are tapped and attacking"), One with the Kami ("enchanted creature or another
/// modified creature you control dies, create x 1/1 … spirit creature tokens, where x is that creature's power"), Ian the
/// Reckless ("if it's modified"), M'Baku, Jabari Chieftain ("if that player is the monarch"), Ancient Cellarspawn ("if the
/// amount of mana spent to cast it was less than its mana value, target opponent loses life equal to the difference"), Armory
/// Automaton, Gatewatch Beacon and Baldin, Century Herdmaster.
/// </summary>
public sealed class ReactiveOneOffTriggerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class All : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer ? x.Player == P1 : state.Object(x.Object.Value)?.Controller == P0).Take(Math.Max(1, targets.Max))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), new All(), new All(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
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

    static void Attack(Game game, ObjectId attacker)
    {
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P1))));
        Settle(game);
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Anduril_makes_attacking_spirits_for_a_legendary_bearer(bool legendary, bool attacking)
    {
        var game = Started();
        var bearer = Put(game, legendary ? Bear with { Supertypes = ["Legendary"] } : Bear);
        Put(game, Cards.Named("Andúril, Flame of the West"), attachTo: bearer);
        Settle(game);
        Attack(game, bearer);
        var spirits = game.BattlefieldOf(0).Where(x => x.Card.Subtypes.Contains("Spirit")).ToList();
        Assert.Equal(2, spirits.Count);
        Assert.All(spirits, x => Assert.True(x.Tapped));
        Assert.All(spirits, x => Assert.Equal(attacking, x.Attacking));
    }

    [Theory]
    [InlineData("enchanted", 2)]
    [InlineData("modified", 3)]
    [InlineData("plain", 0)]
    public void One_with_the_kami_makes_spirits_by_the_dying_creatures_power(string which, int spirits)
    {
        var game = Started();
        var enchanted = Put(game, Bear);
        Put(game, Cards.Named("One with the Kami"), attachTo: enchanted);
        var other = Put(game, Bear);
        if (which == "modified")
            game.Emit(new CountersChanged(other, "+1/+1", 1));
        Settle(game);
        game.Destroy(which == "enchanted" ? enchanted : other);
        Settle(game);
        Assert.Equal(spirits, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Spirit")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ian_hits_you_and_a_target_only_when_modified(bool modified)
    {
        var game = Started();
        var ian = Put(game, Cards.Named("Ian the Reckless"));
        if (modified)
            game.Emit(new CountersChanged(ian, "+1/+1", 1));
        Settle(game);
        var power = Characteristics.Of(game.State, game.State.Object(ian)).Power;
        Attack(game, ian);
        Assert.Equal(modified ? 20 - power : 20, game.P0().Life);
        Assert.Equal(modified ? 20 - power : 20, game.P1().Life);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Mbaku_pumps_an_attacker_of_the_monarch(bool theyAreMonarch, int power)
    {
        var game = Started();
        Put(game, Cards.Named("M'Baku, Jabari Chieftain"));
        game.Emit(new BecameMonarch(theyAreMonarch ? P1 : P0));
        var bear = Put(game, Bear);
        Settle(game);
        Attack(game, bear);
        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Theory]
    [InlineData("Horror", 19)] // {2}{B} cast for {1}{B}
    [InlineData("Bear", 20)]
    public void Ancient_cellarspawn_drains_the_mana_not_spent(string type, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Ancient Cellarspawn"));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"));
        Settle(game);
        var spell = Put(game, Cards.Vanilla("Lurker", "{2}{B}", 2, 2, type), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
        Assert.Equal(life, game.P1().Life);
    }

    [Fact]
    public void Armory_automaton_takes_up_the_equipment_as_it_enters()
    {
        var game = Started();
        var splitter = Put(game, Cards.Named("Bonesplitter"));
        Settle(game);
        var automaton = Put(game, Cards.Named("Armory Automaton"));
        Settle(game);
        Assert.Equal(automaton, game.State.Object(splitter).AttachedTo);
    }

    [Fact]
    public void Gatewatch_beacon_moves_a_loyalty_counter_to_an_entering_planeswalker()
    {
        var game = Started();
        var beacon = Put(game, Cards.Named("Gatewatch Beacon"));
        Settle(game);
        var loyalty = game.State.Object(beacon).CountersOf("loyalty");
        var jace = Put(game, Cards.Named("Jace Beleren"));
        var start = game.State.Object(jace).CountersOf("loyalty");
        Settle(game);
        Assert.Equal(loyalty - 1, game.State.Object(beacon).CountersOf("loyalty"));
        Assert.Equal(start + 1, game.State.Object(jace).CountersOf("loyalty"));
    }

    [Fact]
    public void Baldin_toughens_his_targets_by_the_cards_in_hand()
    {
        var game = Started();
        var baldin = Put(game, Cards.Named("Baldin, Century Herdmaster"));
        var bear = Put(game, Bear);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, Zone.Hand);
        Settle(game);
        var hand = game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        Attack(game, baldin);
        Assert.Equal(2 + hand, Characteristics.Of(game.State, game.State.Object(bear)).Toughness);
    }
}
