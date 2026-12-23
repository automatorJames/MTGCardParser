namespace MTGEngine.Tests;

/// <summary>What objects become, are still or are no longer, combat phases added to a turn, and one card more than were put away, read by the rules and not from overrides.</summary>
public sealed class BecomingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>Says yes, and aims at the opponent where it can.</summary>
    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.Player == P1).Concat(targets.Candidates.Where(x => x.Player is null)).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, int owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Ready(Game game)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
    }

    static IEnumerable<ActivateAbility> Abilities(Game game, ObjectId source, string says) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source && x.Text.Contains(says, StringComparison.OrdinalIgnoreCase));

    static bool OnBattlefield(Game game, ObjectId id) => game.State.Object(id) is { Zone: Zone.Battlefield };

    static (int, int) Stats(Game game, ObjectId id) =>
        (Characteristics.Of(game.State, game.State.Object(id)).Power, Characteristics.Of(game.State, game.State.Object(id)).Toughness);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    [Fact]
    public void Tanazir_gives_its_power_and_toughness_until_end_of_turn()
    {
        var game = Start();
        var tanazir = Put(game, Cards.Named("Tanazir Quandrix"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Attack(game, tanazir);
        Assert.Equal(((4, 4), (5, 5), (2, 2)), (Stats(game, tanazir), Stats(game, bear), Stats(game, theirs)));
        // What they became stays as it was then, also when Tanazir grows.
        game.Emit(new CountersChanged(tanazir, "+1/+1", 2));
        Assert.Equal((5, 5), Stats(game, bear));
        game.Emit(new TemporaryEffectsExpired(1));
        Assert.Equal((3, 3), Stats(game, bear));
    }

    [Fact]
    public void Swamps_are_creatures_and_still_lands()
    {
        var game = Start();
        var swamp = Put(game, Cards.Basic("Swamp"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        Put(game, Cards.Named("Kormus Bell"), 0);
        Assert.Equal((1, 1), Stats(game, swamp));
        var types = Characteristics.Of(game.State, game.State.Object(swamp)).Types;
        Assert.True(types.Contains("Creature") && types.Contains("Land"));
        Assert.DoesNotContain("Creature", Characteristics.Of(game.State, game.State.Object(forest)).Types);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 1)]
    public void Quantum_riddler_draws_one_more_with_one_card_or_none(int inHand, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named("Quantum Riddler"), 0);
        game.State.Player(P0).Hand.ToList().ForEach(x => game.MoveToZone(x, Zone.Library, P0, position: 0));
        for (var i = 0; i < inHand; i++)
            Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        var before = game.State.Player(P0).Hand.Count;
        game.Draw(P0, drawn == 3 ? 2 : 1);
        Assert.Equal(drawn, game.State.Player(P0).Hand.Count - before);
    }

    [Fact]
    public void Path_of_the_pyromancer_draws_one_more_than_were_discarded()
    {
        var game = Start();
        game.State.Player(P0).Hand.ToList().ForEach(x => game.MoveToZone(x, Zone.Library, P0, position: 0));
        var path = Put(game, Cards.Named("Path of the Pyromancer"), 0, Zone.Hand);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        Ready(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == path), P0);
        Settle(game);
        Assert.Equal(4, game.State.Player(P0).Hand.Count);
    }
}
