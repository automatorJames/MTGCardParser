namespace MTGEngine.Tests;

/// <summary>What an object isn't or doesn't have, counters removed from among several permanents, and "the last chosen color", read by the rules and not from overrides.</summary>
public sealed class NegativeNarrowingTests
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

    [Fact]
    public void Winds_of_rath_spares_the_enchanted_creature()
    {
        var game = Start();
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        var armored = Put(game, Cards.Named("Grizzly Bears"), 1);
        var armor = Put(game, Cards.Named("Chromatic Armor"), 1);
        game.Emit(new Attached(armor, armored));
        var winds = Put(game, Cards.Named("Winds of Rath"), 0, Zone.Hand);
        Ready(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == winds), P0);
        Settle(game);
        Assert.Equal((false, true), (OnBattlefield(game, bear), OnBattlefield(game, armored)));
    }

    [Fact]
    public void Chromatic_armor_prevents_only_the_chosen_colors_damage()
    {
        var game = Start();
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var armor = Put(game, Cards.Named("Chromatic Armor"), 0);
        game.Emit(new Attached(armor, bear));
        game.Emit(new ChoiceRecorded(armor, "Color", "Red"));
        game.Emit(new ChoiceRecorded(armor, "Color", "Green"));
        var green = Put(game, Cards.Named("Grizzly Bears"), 1);
        var red = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);
        game.DealDamage(green, TargetRef.Of(bear), 1, false);
        Assert.Equal(0, game.State.Object(bear).Damage);
        game.DealDamage(red, TargetRef.Of(bear), 1, false);
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void The_filigree_sylex_takes_ten_oil_counters_from_several_permanents(int each, bool enough)
    {
        var game = Start();
        var sylex = Put(game, Cards.Named("The Filigree Sylex"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), 1);
        game.Emit(new CountersChanged(sylex, "oil", each));
        game.Emit(new CountersChanged(bear, "oil", each));
        // Counters on an opponent's permanent don't count.
        game.Emit(new CountersChanged(theirs, "oil", 9));
        Ready(game);
        var burn = Abilities(game, sylex, "ten oil counters").ToList();
        Assert.Equal(enough, burn.Count > 0);
        if (!enough)
            return;
        game.Take(burn[0], P0);
        Settle(game);
        Assert.False(OnBattlefield(game, sylex));
        Assert.Equal(0, game.State.Object(bear).CountersOf("oil"));
        Assert.Equal((9, 10), (game.State.Object(theirs).CountersOf("oil"), game.State.Player(P1).Life));
    }
}
