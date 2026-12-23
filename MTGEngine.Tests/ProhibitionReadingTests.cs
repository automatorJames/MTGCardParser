namespace MTGEngine.Tests;

/// <summary>What players can't do and what can't happen to permanents, tokens of a color or kind, and cards chosen by lot, read by the rules and not from overrides.</summary>
public sealed class ProhibitionReadingTests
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

    static void Ready(Game game)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>"Each opponent who controls more lands than you can't play lands".</summary>
    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(2, 1, false)]
    public void Ward_of_bones_stops_who_has_more_lands(int mine, int theirs, bool can)
    {
        var game = Start();
        Put(game, Cards.Named("Ward of Bones"), 1);
        for (var i = 0; i < mine; i++)
            Put(game, Cards.Basic("Forest"), 0);
        for (var i = 0; i < theirs; i++)
            Put(game, Cards.Basic("Plains"), 1);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == land));
    }

    /// <summary>"Each player who has cast a nonartifact spell this turn can't cast additional nonartifact spells": one, and artifacts after it.</summary>
    [Fact]
    public void Ethersworn_canonist_allows_one_nonartifact_spell()
    {
        var game = Start();
        Put(game, Cards.Named("Ethersworn Canonist"), 0);
        var first = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        var artifact = Put(game, Cards.Named("Bonesplitter"), 0, Zone.Hand);
        Ready(game);
        Assert.True(Castable(game, first));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        Ready(game);
        Assert.Equal((false, true), (Castable(game, second), Castable(game, artifact)));
    }

    /// <summary>"Create an 8/8 beast creature token that's red, green, and white", "a 3/3 kavu creature token with trample that's all colors".</summary>
    [Theory]
    [InlineData("Godsire", 3)]
    [InlineData("Planewide Celebration", 5)]
    public void Tokens_have_the_colors_said_after_them(string name, int colors)
    {
        var token = Cards.Named(name).Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<TokenSpec>().Single();
        Assert.Equal(colors, token.Colors.Count);
    }

    /// <summary>"Choose a card at random in your graveyard. If it's a creature card, put it onto the battlefield. Otherwise, put it into your hand".</summary>
    [Theory]
    [InlineData("Grizzly Bears", Zone.Battlefield)]
    [InlineData("Divination", Zone.Hand)]
    public void Deadbridge_chant_puts_the_card_where_its_kind_goes(string name, Zone zone)
    {
        var game = Start();
        Put(game, Cards.Named("Deadbridge Chant"), 0);
        Settle(game);
        foreach (var card in game.State.Player(P0).Graveyard.ToList())
            game.MoveToZone(card, Zone.Exile, P0);
        var lying = Put(game, Cards.Named(name), 0, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(zone, game.State.Object(lying).Zone);
    }

    /// <summary>Tapped as she enters, and held for as long as she is there.</summary>
    [Fact]
    public void Spider_woman_holds_what_she_tapped()
    {
        var game = Start();
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        var woman = Put(game, Cards.Named("Spider-Woman, Secret Agent"), 0);
        Settle(game);
        Assert.True(game.State.Object(bear).Tapped);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).Cant("Untap") || game.State.Temporary.Any(x => x.Target == bear && x.DoesntUntap && x.ActiveIn(game.State)));
        game.MoveToZone(woman, Zone.Graveyard, P0);
        Assert.DoesNotContain(game.State.Temporary, x => x.Target == bear && x.DoesntUntap && x.ActiveIn(game.State));
    }

    /// <summary>"The greatest mana value among cards in exile": every player's.</summary>
    [Fact]
    public void Ulamog_counts_cards_in_exile()
    {
        var game = Start();
        Put(game, Cards.Named("Divination"), 1, Zone.Exile);
        Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Exile);
        var ulamog = Put(game, Cards.Named("Ulamog, the Defiler"), 0);
        Assert.Equal(3, game.State.Object(ulamog).CountersOf("+1/+1"));
    }
}
