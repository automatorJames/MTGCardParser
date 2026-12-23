namespace MTGEngine.Tests;

/// <summary>Amounts counted, summed and set, read by the rules and not from overrides.</summary>
public sealed class AmountWordingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            ChooseNumber => new DecisionResponse(Number: 3),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    readonly Eager _mine = new();

    Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), _mine, new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        return game;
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

    static void Ready(Game game, PlayerId player, params Color[] colors)
    {
        foreach (var color in colors)
            game.Emit(new ManaAdded(player, color, 6));
        game.Emit(new PriorityGiven(player));
    }

    static CardDefinition Creature(string name, string cost, string type = "Bear") => Cards.Vanilla(name, cost, 2, 2, type);

    /// <summary>Casts one of player 0's spells with all the mana it could want.</summary>
    static void Cast(Game game, string name)
    {
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Emit(new SummoningSicknessCleared(P0));
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>"Gets +x/+y, where x is half the number of forests you control, rounded down, and y is half …, rounded up": each its own.</summary>
    [Fact]
    public void An_x_and_a_y()
    {
        var game = Start();
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var aspect = Put(game, Cards.Named("Aspect of Wolf"), 0, Zone.Hand);
        game.MoveToZone(aspect, Zone.Battlefield, P0);
        game.Emit(new Attached(aspect, bear));
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((3, 4), (traits.Power, traits.Toughness));
    }

    /// <summary>"Gets +x/+y, where x is the exiled creature card's power and y is its toughness": both the card's.</summary>
    [Fact]
    public void The_size_of_the_exiled_card()
    {
        var game = Start();
        var model = Put(game, Cards.Vanilla("Model", "{G}", 3, 4, "Beast"), 1);
        _mine.Wanted.Add(TargetRef.Of(model));
        var ingester = Put(game, Cards.Named("Phyrexian Ingester"), 0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(model).Zone);
        var traits = Characteristics.Of(game.State, game.State.Object(ingester));
        Assert.Equal((6, 7), (traits.Power, traits.Toughness));
    }

    /// <summary>"Create a black … token. Its power is equal to that card's power and its toughness is equal to that card's toughness".</summary>
    [Theory]
    [InlineData("Ritual of the Returned", Zone.Graveyard, 0)]
    [InlineData("Broken Visage", Zone.Battlefield, 1)]
    public void A_token_the_size_of(string spell, Zone zone, int owner)
    {
        var game = Start();
        var model = Put(game, Cards.Vanilla("Model", "{G}", 3, 5, "Beast"), owner, zone);
        if (zone == Zone.Battlefield)
            game.Emit(new AttackersDeclared(new(owner), [model]));
        _mine.Wanted.Add(TargetRef.Of(model));
        Cast(game, spell);
        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal((3, 5), (traits.Power, traits.Toughness));
    }

    /// <summary>"The number of cards that were put into target player's graveyard from their library this turn", "from anywhere": cards, by where they came from.</summary>
    [Fact]
    public void Cards_put_into_a_graveyard()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Creature("Milled", "{G}"), 0, Zone.Library);
        foreach (var card in game.State.Player(P0).Library.Take(3).ToList())
            game.MoveToZone(card, Zone.Graveyard);
        game.MoveToZone(Put(game, Creature("Died", "{G}"), 0), Zone.Graveyard);
        _mine.Wanted.Add(TargetRef.Of(P0));
        var before = game.State.Player(P0).Hand.Count;
        Cast(game, "Cruel Calculations");
        Assert.Equal(before + 3, game.State.Player(P0).Hand.Count);
    }

    /// <summary>"You gain life equal to the number of cards shuffled into your library this way": the nonland cards.</summary>
    [Fact]
    public void Cards_shuffled_in_this_way()
    {
        var game = Start();
        var elixir = Put(game, Cards.Named("Elixir"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Creature("Buried", "{G}"), 0, Zone.Graveyard);
        Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        game.Emit(new Untapped(elixir));
        Activate(game, elixir);
        Assert.Equal((23, 1), (Life(game, P0), game.State.Player(P0).Graveyard.Count));
    }

    /// <summary>"Loses life equal to the damage already dealt to that player this turn".</summary>
    [Fact]
    public void The_damage_already_dealt()
    {
        var game = Start();
        game.DealDamage(Put(game, Creature("Mine", "{G}"), 0), TargetRef.Of(P1), 4, combat: false);
        _mine.Wanted.Add(TargetRef.Of(P1));
        Cast(game, "Final Punishment");
        Assert.Equal(12, Life(game, P1));
    }

    /// <summary>"X plus 3 damage to you, where x is the number of creatures that died this way".</summary>
    [Fact]
    public void Creatures_that_died_this_way()
    {
        var game = Start();
        Put(game, Creature("One", "{G}"), 0);
        Put(game, Creature("Two", "{G}"), 1);
        Put(game, Creature("Black", "{B}"), 1);
        Cast(game, "Hellfire");
        Assert.Equal(15, Life(game, P0));
    }

    /// <summary>"Gets +1/+1 for each +1/+1 counter on this aura and has reach and trample": the keywords once, and with no counters too.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 4)]
    public void A_bonus_for_each_and_more(int counters, int power)
    {
        var game = Start();
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        var hydra = Put(game, Cards.Named("Nyxborn Hydra"), 0, Zone.Hand);
        game.MoveToZone(hydra, Zone.Battlefield, P0);
        if (counters > 0)
            game.Emit(new CountersChanged(hydra, "+1/+1", counters));
        game.Emit(new Attached(hydra, bear));
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal((power, true), (traits.Power, traits.HasKeyword("Trample")));
    }
}
