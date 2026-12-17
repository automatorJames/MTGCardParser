namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-five, from a Sonnet subagent playtest: Temur Devotee's "{1}: add {g}, {u}, or {r}.
/// activate only once each turn" wasn't counted toward what could be cast, since payment looked only at filters that tap;
/// and Shark Typhoon's "when you cycle this card, create an x/x … shark" made a 0/0, the cycling's X not carried to it.
/// </summary>
public sealed class EngineRoundNineHundredFortyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    [Theory]
    // An Island and four Forests: the Devotee turns a Forest's mana into the second {U}.
    [InlineData(false, true)]
    // Its once a turn already spent: one {U} only.
    [InlineData(true, false)]
    public void Temur_devotees_untapped_filter_counts_toward_what_can_be_cast(bool usedThisTurn, bool castable)
    {
        var game = Started();
        var devotee = Put(game, Cards.Named("Temur Devotee"), P0);
        Put(game, Cards.Basic("Island"), P0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), P0);
        var drake = Put(game, Cards.Named("Spiketail Drake"), P0, Zone.Hand);
        if (usedThisTurn)
            game.Emit(new ManaAbilityActivated(devotee, 1));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == drake);
        Assert.Equal(castable, cast is not null);
        if (cast is null)
            return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(drake).Zone);
        // Not tapped: the filter costs only mana.
        Assert.False(game.State.Object(devotee).Tapped);
        Assert.Equal(1, game.State.Activations.GetValueOrDefault($"{devotee}:1"));
    }

    [Theory]
    // Five Islands: cycling {X}{1}{U} with X = 3, a 3/3 Shark.
    [InlineData(5, 3)]
    // Two: X = 0, and the 0/0 Shark dies.
    [InlineData(2, 0)]
    public void Shark_typhoons_cycling_trigger_makes_a_shark_as_big_as_the_x_paid(int islands, int size)
    {
        var game = Started();
        for (var i = 0; i < islands; i++)
            Put(game, Cards.Basic("Island"), P0);
        var typhoon = Put(game, Cards.Named("Shark Typhoon"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == typhoon), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(typhoon).Zone);
        var sharks = game.State.Battlefield.Where(x => x.Card.Name.Contains("Shark")).ToList();
        if (size == 0)
            Assert.Empty(sharks);
        else
        {
            var shark = Assert.Single(sharks);
            var traits = Characteristics.Of(game.State, shark);
            Assert.Equal((size, size), (traits.Power, traits.Toughness));
            Assert.True(traits.HasKeyword("Flying"));
        }
    }
}
