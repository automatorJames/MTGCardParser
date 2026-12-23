namespace MTGEngine.Tests;

/// <summary>Two effects in one sentence, "do this(,) and do that", read by the rules and not from overrides.</summary>
public sealed class JoinedEffectTests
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

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    /// <summary>"Tap up to one target creature you don't control, and that creature doesn't untap during its controller's next untap step".</summary>
    [Fact]
    public void Tapped_and_kept_tapped()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        var theirs = Put(game, Creature("Theirs", "{G}"), 1);
        var other = Put(game, Creature("Other", "{G}"), 1);
        _mine.Wanted.AddRange([TargetRef.Of(mine), TargetRef.Of(theirs)]);
        Cast(game, "Winterthorn Blessing");
        Assert.Equal((1, true, false), (game.State.Object(mine).CountersOf("+1/+1"), Tapped(game, theirs), Tapped(game, other)));
    }

    /// <summary>"If a goblin is sacrificed this way, that player creates two 1/1 black goblin rogue creature tokens, and those tokens gain haste": both only if so.</summary>
    [Theory]
    [InlineData("Goblin", 2)]
    [InlineData("Bear", 0)]
    public void Both_halves_under_the_same_if(string type, int tokens)
    {
        var game = Start();
        Put(game, Creature("Victim", "{G}", type), 1);
        _mine.Wanted.Add(TargetRef.Of(P1));
        Cast(game, "Warren Weirding");
        var made = game.State.Battlefield.Where(x => x.IsToken).ToList();
        Assert.Equal(tokens, made.Count);
        Assert.All(made, x => Assert.True(x.Controller == P1 && Characteristics.Of(game.State, x).HasKeyword("Haste")));
    }

    /// <summary>"If it's night, it becomes day. Otherwise, it becomes night".</summary>
    [Fact]
    public void Night_and_day_in_turn()
    {
        var game = Start();
        var celestus = Put(game, Cards.Named("The Celestus"), 0);
        Settle(game);
        var before = game.State.DayNight;
        Activate(game, celestus);
        var after = game.State.DayNight;
        Assert.NotEqual(before, after);
        game.Emit(new Untapped(celestus));
        Activate(game, celestus);
        Assert.NotEqual(after, game.State.DayNight);
    }
}
