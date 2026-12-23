namespace MTGEngine.Tests;

/// <summary>What spells and abilities cost, and what is cast for nothing, read by the rules and not from overrides.</summary>
public sealed class CostWordingTests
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

    static int Generic(Game game, ObjectId spell, PlayerId player)
    {
        var card = game.State.Object(spell);
        return game.CostToCast(card, player, card.Card.ManaCost, null).Generic;
    }

    /// <summary>What a change to costs makes of a creature spell that costs {3} and one colored mana.</summary>
    [Theory]
    [InlineData("Goblin Anarchomancer", "{3}{G}", 2, 2, "Bear", 2)]
    [InlineData("Goblin Anarchomancer", "{3}{U}", 2, 2, "Bear", 3)]
    [InlineData("Ancient Cellarspawn", "{3}{U}", 2, 2, "Horror", 2)]
    [InlineData("Ancient Cellarspawn", "{3}{U}", 2, 2, "Bear", 3)]
    [InlineData("Doran, Besieged by Time", "{3}{G}", 2, 3, "Bear", 2)]
    [InlineData("Doran, Besieged by Time", "{3}{G}", 3, 3, "Bear", 3)]
    public void Spells_of_a_kind_cost_less(string source, string cost, int power, int toughness, string type, int left)
    {
        var game = Start();
        Put(game, Cards.Named(source), 0);
        var card = Cards.Vanilla("Spell", cost, power, toughness, type);
        Assert.Equal((left, 3), (Generic(game, Put(game, card, 0, Zone.Hand), P0), Generic(game, Put(game, card, 1, Zone.Hand), P1)));
    }

    /// <summary>"Each creature spell you cast costs {1} less to cast if it has mutate".</summary>
    [Theory]
    [InlineData("Auspicious Starrix", true)]
    [InlineData("Craw Wurm", false)]
    public void Only_one_with_the_keyword_costs_less(string name, bool less)
    {
        var game = Start();
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        var before = Generic(game, spell, P0);
        Put(game, Cards.Named("Pollywog Symbiote"), 0);
        Assert.Equal(before - (less ? 1 : 0), Generic(game, spell, P0));
    }

    /// <summary>"Each artifact spell costs {1} more to cast for each artifact its controller controls": those of whoever casts it.</summary>
    [Fact]
    public void For_each_artifact_its_controller_controls()
    {
        var game = Start();
        Put(game, Cards.Named("Hum of the Radix"), 0);
        foreach (var owner in new[] { 0, 1, 1 })
            Put(game, Cards.Named("Ornithopter"), owner);
        var mine = Put(game, Cards.Named("Ornithopter"), 0, Zone.Hand);
        var theirs = Put(game, Cards.Named("Ornithopter"), 1, Zone.Hand);
        Assert.Equal((1, 2), (Generic(game, mine, P0), Generic(game, theirs, P1)));
    }

    /// <summary>"Spells you cast but don't own cost {1} less to cast".</summary>
    [Fact]
    public void Spells_cast_but_not_owned()
    {
        var game = Start();
        Put(game, Cards.Named("Gonti, Canny Acquisitor"), 0);
        var card = Creature("Spell", "{3}{G}");
        Assert.Equal((3, 2), (Generic(game, Put(game, card, 0, Zone.Exile), P0), Generic(game, Put(game, card, 1, Zone.Exile), P0)));
    }

    /// <summary>"The first non-lemur creature spell with flying you cast during each of your turns": in yours only.</summary>
    [Theory]
    [InlineData(1, "Wind Drake", 1)]
    [InlineData(2, "Wind Drake", 2)]
    [InlineData(1, "Craw Wurm", 4)]
    public void The_first_during_each_of_your_turns(int turn, string name, int left)
    {
        var game = Start();
        Put(game, Cards.Named("Momo, Friendly Flier"), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Emit(new TurnBegan(turn, new((turn + 1) % 2)));
        game.Emit(new StepBegan(Step.Main1, new((turn + 1) % 2)));
        Assert.Equal(left, Generic(game, spell, P0));
    }

    /// <summary>"You may cast an artifact spell from your hand with mana value less than or equal to the number of ingenuity counters on lady octopus".</summary>
    [Theory]
    [InlineData("Ornithopter", Zone.Battlefield)]
    [InlineData("Grizzly Bears", Zone.Hand)]
    public void Cast_for_nothing_from_hand(string name, Zone ends)
    {
        var game = Start();
        var octopus = Put(game, Cards.Named("Lady Octopus, Inspired Inventor"), 0);
        game.Emit(new SummoningSicknessCleared(P0));
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Ready(game, P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == octopus), P0);
        Settle(game);
        Assert.Equal(ends, game.State.Object(card).Zone);
    }

    /// <summary>"Target opponent mills nine cards, then you may cast an instant or sorcery spell from that player's graveyard": theirs, not one's own.</summary>
    [Theory]
    [InlineData(1, Zone.Exile)]
    [InlineData(0, Zone.Graveyard)]
    public void Cast_from_the_graveyard_named(int owner, Zone ends)
    {
        var game = Start();
        var held = Put(game, Cards.Named("Divination"), owner, Zone.Graveyard);
        _mine.Wanted.Add(TargetRef.Of(P1));
        var squall = Put(game, Cards.Named("Sorcerous Squall"), 0, Zone.Hand);
        Ready(game, P0, Color.Blue, Color.Black);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == squall), P0);
        Settle(game);
        Assert.Equal(ends, game.State.Object(held).Zone);
    }
}
