namespace MTGEngine.Tests;

/// <summary>
/// Kaalia of the Vast ("you may put an angel, demon, or dragon creature card from your hand onto the battlefield tapped and
/// attacking that opponent"), Vexing Radgull ("that player gets two rad counters if they don't have any rad counters"), Tokka
/// &amp; Rahzar, Unsupervised (a leaves-the-battlefield trigger once each turn) and Roar of Resistance ("creatures attacking your
/// opponents … get +2/+0").
/// </summary>
public sealed class ReactiveAttackPutTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Max))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), new Yes(), new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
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
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P1))));
        Settle(game);
    }

    [Theory]
    [InlineData("Dragon", true)]
    [InlineData("Bear", false)]
    public void Kaalia_puts_an_angel_demon_or_dragon_into_the_attack(string type, bool put)
    {
        var game = Started();
        var kaalia = Put(game, Cards.Named("Kaalia of the Vast"));
        var card = Put(game, Cards.Vanilla("Beast", "{4}{R}{R}", 6, 6, type), Zone.Hand);
        Settle(game);
        Attack(game, kaalia);
        var now = game.State.Object(card);
        Assert.Equal(put ? Zone.Battlefield : Zone.Hand, now.Zone);
        Assert.Equal(put, now.Attacking);
        Assert.Equal(put, now.Tapped);
    }

    [Fact]
    public void Vexing_radgull_gives_rad_counters_to_a_player_without_any()
    {
        var game = Started();
        var gull = Put(game, Cards.Named("Vexing Radgull"));
        Settle(game);
        game.Emit(new DamageDealt(gull, TargetRef.Of(P1), 1, true));
        Settle(game);
        Assert.Equal(2, game.P1().CountersOf("rad"));
        game.Emit(new DamageDealt(gull, TargetRef.Of(P1), 1, true));
        Settle(game);
        Assert.InRange(game.P1().CountersOf("rad"), 2, 3); // proliferate, not two more
    }

    [Fact]
    public void Tokka_and_rahzar_grow_once_a_turn_as_creatures_leave()
    {
        var game = Started();
        var twins = Put(game, Cards.Named("Tokka & Rahzar, Unsupervised"));
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        var second = Put(game, Cards.Vanilla("Elk", "{1}{G}", 2, 2));
        Settle(game);
        game.Destroy(first);
        Settle(game);
        game.Destroy(second);
        Settle(game);
        Assert.Equal(1, game.State.Object(twins).CountersOf("+1/+1"));
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Treasure")));
    }

    /// <summary>
    /// Pick Up the Pace's card is exiled with it and castable after you attacked. (Its "you may play cards exiled with this
    /// enchantment" doesn't offer lands yet: the engine's exiled-with permission, Game.ExiledPlayPermission, skips them.)
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)] // a creature that was there before this turn
    public void Pick_up_the_pace_exiles_for_a_newcomer_and_lets_it_be_cast(bool enteredThisTurn, bool exiled)
    {
        var game = Started();
        Put(game, Cards.Named("Pick Up the Pace"));
        Put(game, Cards.Basic("Mountain"));
        Put(game, Cards.Basic("Mountain"));
        var veteran = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var attacker = enteredThisTurn ? Put(game, Cards.Vanilla("Elk", "{1}{G}", 2, 2)) : veteran;
        var top = Put(game, Cards.Vanilla("Goblin", "{1}{R}", 2, 1), Zone.Hand);
        game.MoveToZone(top, Zone.Library, P0, position: 0);
        Settle(game);
        Attack(game, attacker);
        Assert.Equal(exiled ? Zone.Exile : Zone.Library, game.State.Object(top).Zone);
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal(exiled, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == top));
    }

    [Fact]
    public void Roar_of_resistance_pumps_your_attackers_when_paid()
    {
        var game = Started();
        Put(game, Cards.Basic("Mountain"));
        Put(game, Cards.Basic("Mountain"));
        Put(game, Cards.Named("Roar of Resistance"));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        Settle(game);
        Attack(game, bear);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }
}
