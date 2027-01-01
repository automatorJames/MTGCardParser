namespace MTGEngine.Tests;

/// <summary>What is done with cards, played from exile, compared with a spell just dealt with, and put here and there, read by the rules and not from overrides.</summary>
public sealed class CardsMovedReadingTests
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

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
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

    static void Ready(Game game, params Color[] colors)
    {
        foreach (var color in colors)
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>"With equal or lesser mana value" after "return target spell or nonland permanent": than what was returned.</summary>
    [Theory]
    [InlineData("Divination", true)]
    [InlineData("Inspiration", false)]
    public void Press_the_enemy_casts_up_to_what_it_returned(string name, bool cast)
    {
        var game = Start();
        var returned = Put(game, Cards.Basic("Forest") with { Name = "Ogre", Types = ["Creature"], Subtypes = [], ManaCost = ManaCost.Parse("{3}"), Power = 3, Toughness = 3 }, 1);
        var spell = Put(game, name == "Divination" ? Cards.Named(name) : Cards.Named("Divination") with { Name = name, ManaCost = ManaCost.Parse("{3}{U}") }, 0, Zone.Hand);
        var press = Put(game, Cards.Named("Press the Enemy"), 0, Zone.Hand);
        Ready(game, Color.Blue);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == press), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(returned).Zone);
        Assert.Equal(cast ? Zone.Graveyard : Zone.Hand, game.State.Object(spell).Zone);
    }

    /// <summary>Cards in exile with croak counters can be cast, and others there can't.</summary>
    [Theory]
    [InlineData("Grolnok, the Omnivore", "croak", 0)]
    [InlineData("Haldan, Avid Arcanist", "fetch", 0)]
    [InlineData("Draugr Necromancer", "ice", 1)]
    public void Only_what_has_the_counter_is_cast_from_exile(string holder, string counter, int owner)
    {
        var game = Start();
        var held = Put(game, Cards.Named(holder), 0);
        var croaks = Put(game, Cards.Named("Divination"), owner, Zone.Exile);
        var silent = Put(game, Cards.Named("Divination"), owner, Zone.Exile);
        // ("Cards you exiled that have fetch counters on them", Haldan.)
        foreach (var gone in new[] { croaks, silent })
            game.Emit(new ExiledWith(new ExileLink(held, game.State.Object(held).ZoneChangeCount, gone, game.State.Object(gone).ZoneChangeCount, P0, P0)));
        game.Emit(new CountersChanged(croaks, counter, 1));
        Ready(game, Color.Blue);
        Assert.Equal((true, false), (Castable(game, croaks), Castable(game, silent)));
    }

    /// <summary>One card to the hand, one on top and one on the bottom.</summary>
    [Fact]
    public void Telling_time_puts_one_card_in_each_place()
    {
        var game = Start();
        var time = Put(game, Cards.Named("Telling Time"), 0, Zone.Hand);
        var (hand, library) = (game.State.Player(P0).Hand.Count, game.State.Player(P0).Library.Count);
        var seen = game.State.Player(P0).Library.Take(3).ToList();
        Ready(game, Color.Blue);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == time), P0);
        Settle(game);
        Assert.Equal((hand, library - 1), (game.State.Player(P0).Hand.Count, game.State.Player(P0).Library.Count));
        Assert.Single(seen, x => game.State.Object(x).Zone == Zone.Hand);
        Assert.Single(seen, x => game.State.Player(P0).Library[0] == x);
        Assert.Single(seen, x => game.State.Player(P0).Library[^1] == x);
    }

    /// <summary>One bird attacks with a land on top: "you may put one of them into your hand", and the rest, now none, into the graveyard.</summary>
    [Fact]
    public void What_was_taken_first_is_not_among_the_rest()
    {
        var game = Start();
        Put(game, Cards.Named("Choco, Seeker of Paradise"), 0);
        var birds = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Vanilla("Bird", "{1}", 1, 1, "Bird"), 0)).ToArray();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Library);
        var hand = game.State.Player(P0).Hand.Count;
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. birds], birds.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
        Assert.Equal((hand + 1, 2), (game.State.Player(P0).Hand.Count, game.State.Player(P0).Graveyard.Count));
    }

    /// <summary>"Exiled with this creature … if you cast a spell this way, you may spend mana as though it were mana of any color to cast it".</summary>
    [Fact]
    public void Intellect_devourer_pays_with_any_color()
    {
        var game = Start();
        var devourer = Put(game, Cards.Named("Intellect Devourer"), 0);
        var exiled = Put(game, Cards.Named("Divination"), 1, Zone.Exile);
        var other = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        game.Emit(new ExiledWith(new ExileLink(devourer, game.State.Object(devourer).ZoneChangeCount, exiled, game.State.Object(exiled).ZoneChangeCount)));
        Ready(game, Color.Red);
        Assert.Equal((true, false), (Castable(game, exiled), Castable(game, other)));
    }
}
