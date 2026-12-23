namespace MTGEngine.Tests;

/// <summary>Tokens with a name and abilities of their own, abilities with two triggers, and "a creature named …", read by the rules and not from overrides.</summary>
public sealed class NamedTokenTests
{
    static readonly PlayerId P0 = new(0);

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>Says yes, and takes the first it is offered.</summary>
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

    static void Cast(Game game, string card)
    {
        var id = Put(game, Cards.Named(card), 0, Zone.Hand);
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static List<GameObject> Tokens(Game game) => game.State.Objects.Values.Where(x => x.IsToken && x.Zone == Zone.Battlefield).ToList();

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void A_named_token_grows_with_its_own_ability()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Cast(game, "Bonny Pall, Clearcutter");
        var beau = Assert.Single(Tokens(game));
        Assert.Equal("Beau", beau.Card.Name);
        Assert.Equal((3, 3), (Characteristics.Of(game.State, beau).Power, Characteristics.Of(game.State, beau).Toughness));
    }

    [Fact]
    public void A_named_token_has_its_keywords_and_its_ability()
    {
        var game = Start();
        Cast(game, "Falcon, Winged Wonder");
        var redwing = Assert.Single(Tokens(game));
        Assert.Equal("Redwing", redwing.Card.Name);
        Assert.Contains("Flying", redwing.Card.Keywords);
        Assert.Single(redwing.Card.Abilities.OfType<TriggeredAbility>());
    }

    /// <summary>"When you cast this spell and when this creature dies": once for each.</summary>
    [Fact]
    public void Two_triggers_of_one_ability_both_happen()
    {
        var game = Start();
        Cast(game, "Eldrazi Repurposer");
        Assert.Single(Tokens(game));
        var repurposer = game.State.Objects.Values.Single(x => x.Card.Name == "Eldrazi Repurposer" && x.Zone == Zone.Battlefield);
        game.MoveToZone(repurposer.Id, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    /// <summary>"If you don't control a creature named keimi": the second enchantment spell makes no second one.</summary>
    [Fact]
    public void A_creature_named_so_is_not_made_twice()
    {
        var game = Start();
        Put(game, Cards.Named("Tatsunari, Toad Rider"), 0);
        for (var i = 0; i < 2; i++)
            Cast(game, "Limited Resources");
        Assert.Equal("Keimi", Assert.Single(Tokens(game)).Card.Name);
    }

    /// <summary>The number of tokens is what "x" is, and the ability in quotation marks is each token's.</summary>
    [Fact]
    public void X_after_a_quoted_ability_counts_the_tokens()
    {
        var game = Start();
        Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3, "Ogre"), 0);
        Cast(game, "Tend the Pests");
        Assert.Equal(3, Tokens(game).Count);
        var life = game.State.Player(P0).Life;
        game.MoveToZone(Tokens(game)[0].Id, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(life + 1, game.State.Player(P0).Life);
    }
}
