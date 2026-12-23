namespace MTGEngine.Tests;

/// <summary>Conditions on how things are and counts of what was done, read by the rules and not from overrides.</summary>
public sealed class StateReadingTests
{
    static readonly PlayerId P0 = new(0);

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Plain(), new Plain(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    sealed class Plain : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, int owner = 0)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, new(owner), position: 0);
        return id;
    }

    /// <summary>Two Forests and an Island are two names, where they counted as three lands.</summary>
    [Fact]
    public void Awakened_Amalgam_counts_names()
    {
        var game = Start();
        var amalgam = Put(game, Cards.Named("Awakened Amalgam"));
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Island"));
        var stats = Characteristics.Of(game.State, game.State.Object(amalgam));
        Assert.Equal((2, 2), (stats.Power, stats.Toughness));
    }

    static ObjectId InHand(Game game, CardDefinition card, int owner = 0)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        return id;
    }

    static void Cast(Game game, ObjectId spell)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 8));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>Two cards asked for: one short with one in hand, two short with none.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Skull_Raid_draws_what_was_not_discarded(int held, int drawn)
    {
        var game = Start();
        foreach (var card in game.State.Player(new(1)).Hand.ToList())
            game.MoveToZone(card, Zone.Graveyard);
        for (var i = 0; i < held; i++)
            InHand(game, Cards.Basic("Plains"), 1);
        var raid = InHand(game, Cards.Named("Skull Raid"));
        var before = game.State.Player(P0).Hand.Count - 1;
        Cast(game, raid);
        Assert.Equal(before + drawn, game.State.Player(P0).Hand.Count);
    }

    /// <summary>A card of mana value 2 discovered by "discover 10" is eight short of it.</summary>
    [Fact]
    public void Hit_the_Mother_Lode_makes_the_difference_in_treasures()
    {
        var game = Start();
        var bears = InHand(game, Cards.Named("Grizzly Bears"));
        game.MoveToZone(bears, Zone.Library, P0, position: 0);
        Cast(game, InHand(game, Cards.Named("Hit the Mother Lode")));
        Assert.Equal(8, game.State.Battlefield.Count(x => x.Card.Name.Contains("Treasure")));
    }
}
