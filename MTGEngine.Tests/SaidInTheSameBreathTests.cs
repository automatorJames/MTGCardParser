namespace MTGEngine.Tests;

/// <summary>What the parts of a sentence belong to, played: whom an attack is on, where a counter goes, whose card "it" is, and what stands for as long as a permanent does.</summary>
public sealed class SaidInTheSameBreathTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else as much as it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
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

    static void Ready(Game game, PlayerId player)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(player, color, 6));
        game.Emit(new PriorityGiven(player));
    }

    static void Attack(Game game, ObjectId attacker, TargetRef attacked)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, attacked)));
        Settle(game);
    }

    static (int?, int?) Size(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)) is var now ? (now.Power, now.Toughness) : default;

    /// <summary>"Whenever you attack a player with …" is no attack on a planeswalker; "a player or planeswalker" is either.</summary>
    [Theory]
    [InlineData("Bitter Work", 4, false, 1)]
    [InlineData("Bitter Work", 4, true, 0)]
    [InlineData("Rigo, Streetwise Mentor", 1, false, 1)]
    [InlineData("Rigo, Streetwise Mentor", 1, true, 1)]
    public void Whom_an_attack_is_on(string name, int power, bool walker, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named(name), 0);
        var attacker = Put(game, Cards.Vanilla("Attacker", "{G}", power, 4, "Bear"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 1);
        Settle(game);
        var before = game.State.Player(P0).Hand.Count;
        Attack(game, attacker, walker ? TargetRef.Of(jace) : TargetRef.Of(P1));
        Assert.Equal(drawn, game.State.Player(P0).Hand.Count - before);
    }

    /// <summary>"Exile target nonland card from your graveyard with two time counters on it": no card there has any before it's exiled.</summary>
    [Fact]
    public void Exiled_with_counters()
    {
        var game = Start();
        Put(game, Cards.Named("Doom's Time Platform"), 0);
        Put(game, Cards.Vanilla("Fallen", "{1}{G}", 2, 2, "Bear"), 0, Zone.Graveyard);
        Attack(game, Put(game, Cards.Vanilla("Attacker", "{G}", 2, 2, "Bear"), 0), TargetRef.Of(P1));
        var gone = Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Fallen");
        Assert.Equal((Zone.Exile, 2), (gone.Zone, gone.CountersOf("time")));
    }

    /// <summary>"The exiled creature card's power" is that of the card this attack exiled, not of every card Bioplasm ever has.</summary>
    [Fact]
    public void The_card_exiled_this_time()
    {
        var game = Start();
        var bioplasm = Put(game, Cards.Named("Bioplasm"), 0);
        Settle(game);
        var (power, toughness) = Size(game, bioplasm);
        Put(game, Cards.Vanilla("Small", "{G}", 1, 2, "Bear"), 0, Zone.Library);
        Put(game, Cards.Vanilla("Large", "{G}", 3, 5, "Bear"), 0, Zone.Library);
        Attack(game, bioplasm, TargetRef.Of(P1));
        Assert.Equal((power + 3, toughness + 5), Size(game, bioplasm));
        Attack(game, bioplasm, TargetRef.Of(P1));
        Assert.Equal((power + 4, toughness + 7), Size(game, bioplasm));
    }

    /// <summary>The same for a trigger that waits for the card: 3 damage, and then 1.</summary>
    [Fact]
    public void The_card_exiled_by_this_activation()
    {
        var game = Start();
        var hidetsugu = Put(game, Cards.Named("Hidetsugu, Devouring Chaos"), 0);
        Put(game, Cards.Vanilla("Cheap", "{G}", 1, 1, "Bear"), 0, Zone.Library);
        Put(game, Cards.Vanilla("Dear", "{2}{G}", 3, 3, "Bear"), 0, Zone.Library);
        _mine.Wanted.Add(TargetRef.Of(P1));
        foreach (var life in new[] { 17, 16 })
        {
            game.Emit(new SummoningSicknessCleared(P0));
            game.Emit(new Untapped(hidetsugu));
            Ready(game, P0);
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == hidetsugu && x.Text.Contains("exile the top card", StringComparison.OrdinalIgnoreCase)), P0);
            Settle(game);
            Assert.Equal(life, game.State.Player(P1).Life);
        }
    }

    /// <summary>"If you put a counter on this creature this turn, create a 0/0 … token and put three +1/+1 counters on it": on the token, and only then.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Three_counters_on_the_token(bool counted)
    {
        var game = Start();
        var tender = Put(game, Cards.Named("Fractal Tender"), 0);
        Settle(game);
        if (counted)
            game.Emit(new CountersChanged(tender, "+1/+1", 1, P0));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(counted ? 3 : 0, game.State.Battlefield.Where(x => x.IsToken).Sum(x => x.CountersOf("+1/+1")));
        Assert.Equal(counted ? 1 : 0, game.State.Object(tender).CountersOf("+1/+1"));
    }

    /// <summary>"For each creature destroyed this way, its controller creates a … token": one each.</summary>
    [Fact]
    public void The_controller_of_each()
    {
        var game = Start();
        Put(game, Cards.Vanilla("Mine", "{G}", 2, 2, "Bear"), 0);
        Put(game, Cards.Vanilla("Yours", "{G}", 2, 2, "Bear"), 1);
        Put(game, Cards.Named("The Curse of Fenric"), 0);
        Settle(game);
        Assert.Equal([P0, P1], game.State.Battlefield.Where(x => x.IsToken).Select(x => x.Controller).OrderBy(x => x.Value));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name is "Mine" or "Yours");
    }

    /// <summary>"Return … to the battlefield …. It's a 1/1 Spirit creature": what came back, not Excava.</summary>
    [Fact]
    public void What_came_back_is_a_spirit()
    {
        var game = Start();
        var excava = Put(game, Cards.Named("Excava, the Risen Past"), 0);
        Settle(game);
        var size = Size(game, excava);
        var relic = Put(game, Cards.Named("Mind Stone"), 0, Zone.Graveyard);
        Attack(game, excava, TargetRef.Of(P1));
        var back = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Mind Stone");
        Assert.Equal((1, 1), Size(game, back.Id));
        Assert.Equal(size, Size(game, excava));
    }

    /// <summary>"During your turn, you may play cards from your graveyard": in no one else's.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void From_the_graveyard_in_your_turn(bool mine)
    {
        var game = Start();
        // (Before Hades is there: what would be put into the graveyard is exiled then.)
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Emet-Selch, Unsundered // Hades, Sorcerer of Eld").Back, 0);
        Settle(game);
        if (!mine)
        {
            game.Emit(new TurnBegan(2, P1));
            game.Emit(new StepBegan(Step.Main1, P1));
        }
        Ready(game, P0);
        Assert.Equal(mine, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bolt));
    }

    /// <summary>"If you don't cast that card this way, put it into your hand": that card, not the lands exiled before it.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 0)]
    public void Only_the_card_not_cast(int mountains, int held)
    {
        var game = Start();
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Vanilla("Found", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var spell = Put(game, Cards.Named("Solstice Revelations"), 0, Zone.Hand);
        Ready(game, P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(held, game.State.Player(P0).Hand.Count);
        Assert.Equal(held == 0 ? Zone.Battlefield : Zone.Hand, Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Found").Zone);
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Card.Name == "Forest" && x.Zone == Zone.Exile));
    }
}
