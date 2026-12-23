namespace MTGEngine.Tests;

/// <summary>Events that triggers wait for, read by the rules and not from overrides.</summary>
public sealed class EventWordingTests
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
    readonly Eager _theirs = new();

    Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), _mine, _theirs, 0);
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

    /// <summary>Has player 1 cast a spell, in player 1's own main phase.</summary>
    void TheyCast(Game game, string name)
    {
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var spell = Put(game, Cards.Named(name), 1, Zone.Hand);
        Ready(game, P1, Color.Blue, Color.Red);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        Settle(game);
    }

    static void Attack(Game game, PlayerId player, ObjectId attacker, PlayerId attacked)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(attacked))));
        Settle(game);
    }

    /// <summary>"Whenever you attack with a creature an opponent owns, you gain 2 life and that player loses 2 life".</summary>
    [Theory]
    [InlineData(1, 22, 18)]
    [InlineData(0, 20, 20)]
    public void Attacking_with_what_they_own(int owner, int mine, int theirs)
    {
        var game = Start();
        Put(game, Cards.Named("Nihiloor"), 0);
        Settle(game);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Creature("Borrowed", "{G}"), new(owner), P0, Zone.Battlefield)));
        Attack(game, P0, id, P1);
        Assert.Equal((mine, theirs), (Life(game, P0), Life(game, P1)));
    }

    /// <summary>"When you cast this spell from anywhere other than exile, exile it with three time counters on it".</summary>
    [Fact]
    public void Cast_from_anywhere_but_exile()
    {
        var game = Start();
        Cast(game, "Rory Williams");
        var rory = Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Rory Williams");
        Assert.Equal((Zone.Exile, 3), (rory.Zone, rory.CountersOf("time")));
    }

    /// <summary>"Whenever a desert card is put into your graveyard from your hand or library, put that card onto the battlefield … at the beginning of your next end step".</summary>
    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Battlefield)]
    public void A_desert_from_hand_or_library(Zone from)
    {
        var game = Start();
        Put(game, Cards.Named("Desert Warfare"), 0);
        var desert = Put(game, Cards.Named("Desert"), 0, from);
        if (from == Zone.Battlefield)
            game.Sacrifice(P0, desert);
        else
            game.MoveToZone(desert, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Desert");
    }

    /// <summary>"Whenever an opponent attacks you and/or one or more planeswalkers you control, exile the top card of that player's library".</summary>
    [Fact]
    public void An_opponent_attacks_you()
    {
        var game = Start();
        Put(game, Cards.Named("Cunning Rhetoric"), 0);
        Attack(game, P1, Put(game, Creature("Theirs", "{G}"), 1), P0);
        Assert.Equal("Plains", Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile).Card.Name);
    }

    /// <summary>"Whenever a player attacks one or more of your opponents, that attacking player creates a treasure token".</summary>
    [Fact]
    public void A_player_attacks_your_opponent()
    {
        var game = Start();
        Put(game, Cards.Named("Jolene, the Plunder Queen"), 0);
        Attack(game, P0, Put(game, Creature("Mine", "{G}"), 0), P1);
        // (And one more for Jolene's own "plus an additional treasure token".)
        Assert.Equal([P0, P0], game.State.Battlefield.Where(x => x.IsToken).Select(x => x.Controller));
    }

    /// <summary>"Whenever you sacrifice this artifact or another artifact, … create a token that's a copy of that artifact".</summary>
    [Fact]
    public void This_or_another_is_sacrificed()
    {
        var game = Start();
        Put(game, Cards.Named("Esoteric Duplicator"), 0);
        var ring = Put(game, Cards.Named("Mind Stone"), 0);
        Ready(game, P0, Color.Blue);
        game.Sacrifice(P0, ring);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal("Mind Stone", Assert.Single(game.State.Battlefield, x => x.IsToken).Card.Name);
    }

    /// <summary>"Whenever syr carah or an instant or sorcery spell you control deals damage to a player, exile the top card of your library".</summary>
    [Fact]
    public void A_spell_of_yours_deals_damage()
    {
        var game = Start();
        Put(game, Cards.Named("Syr Carah, the Bold"), 0);
        _mine.Wanted.Add(TargetRef.Of(P1));
        Cast(game, "Shock");
        Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile);
    }

    /// <summary>"Whenever you and/or at least one permanent you control becomes the target of a spell or ability an opponent controls, … 2 damage to that player".</summary>
    [Fact]
    public void You_or_yours_become_the_target()
    {
        var game = Start();
        Put(game, Cards.Named("Leyline of Combustion"), 0);
        _theirs.Wanted.Add(TargetRef.Of(P0));
        TheyCast(game, "Shock");
        Assert.Equal((18, 18), (Life(game, P0), Life(game, P1)));
    }

    /// <summary>"Whenever an opponent scries, surveils, or searches their library, put a +1/+1 counter on {this}. Then {this} deals damage to that player equal to its power".</summary>
    [Fact]
    public void An_opponent_scries()
    {
        var game = Start();
        var river = Put(game, Cards.Named("River Song"), 0);
        TheyCast(game, "Opt");
        Assert.Equal(1, game.State.Object(river).CountersOf("+1/+1"));
        Assert.Equal(20 - Characteristics.Of(game.State, game.State.Object(river)).Power, Life(game, P1));
    }

    /// <summary>"Whenever a spell or ability an opponent controls causes a land to be put into your graveyard from the battlefield, return that card to the battlefield".</summary>
    [Fact]
    public void A_land_destroyed_by_an_opponent_returns()
    {
        var game = Start();
        Put(game, Cards.Named("Sacred Ground"), 0);
        var land = Put(game, Cards.Named("Desert"), 0);
        _theirs.Wanted.Add(TargetRef.Of(land));
        TheyCast(game, "Stone Rain");
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Desert");
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Zone == Zone.Graveyard && x.Card.Name == "Desert");
    }

    /// <summary>"Whenever you sacrifice a permanent during your turn, create a 1/1 white ally creature token".</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Sacrificed_during_your_turn(int turn, int allies)
    {
        var game = Start();
        Put(game, Cards.Named("Tolls of War"), 0);
        var stone = Put(game, Cards.Named("Mind Stone"), 0);
        game.Emit(new TurnBegan(2, new(turn)));
        game.Sacrifice(P0, stone);
        Settle(game);
        Assert.Equal(allies, game.State.Battlefield.Count(x => x.IsToken && Characteristics.Of(game.State, x).Subtypes.Contains("Ally")));
    }
}
