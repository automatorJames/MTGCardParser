namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSixtyTests
{
    static readonly PlayerId P0 = new(0);

    /// <summary>Picks nothing when asked what to discard; otherwise the first candidates.</summary>
    sealed class Agent(bool pickNone) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets { Prompt: "Connive: discard" } when pickNone => new DecisionResponse(Targets: []),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Connive_discards_even_when_the_answer_picks_nothing(bool pickNone)
    {
        // Raffine's Informant drew a Plains and kept it: the discard prompt answered with nothing discarded nothing.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(pickNone), new Agent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic(i == 0 ? "Plains" : "Island"), P0);
        // Cards in hand besides the one drawn, so the discard is a choice.
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        Put(game, Cards.Basic("Plains"), P0, Zone.Hand);
        var informant = Put(game, Cards.Named("Raffine's Informant"), P0, Zone.Hand);
        var before = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == informant), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(informant).Zone);
        // The Informant left the hand, a card was drawn, a card was discarded.
        Assert.Equal(before - 1, game.State.Player(P0).Hand.Count);
        Assert.Single(game.Log.OfType<Discarded>());
    }

    static readonly PlayerId P1 = new(1);

    static Game InMain(IDecisionMaker me = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), me ?? new Agent(false), new Agent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Cut_down_counts_power_and_toughness_together()
    {
        // Cut Down destroyed a 5/4 Steel Leaf Champion: each number 5 or less, the total 9.
        var game = InMain();
        Put(game, Cards.Basic("Swamp"), P0);
        var champion = Put(game, Cards.Named("Steel Leaf Champion"), P1);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1);
        var cut = Put(game, Cards.Named("Cut Down"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cut), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(champion).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
    }

    [Fact]
    public void Make_mischiefs_devil_deals_its_damage_when_it_dies()
    {
        var game = InMain();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        var mischief = Put(game, Cards.Named("Make Mischief"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mischief), P0);
        game.ResolveStack();
        var devil = game.State.Battlefield.Single(x => x.Card.Name.Contains("Devil"));
        var life = game.State.Player(P1).Life;
        game.MoveToZone(devil.Id, Zone.Graveyard, P0);
        game.ResolveStack();
        // Its trigger aims at a target: the opponent or a creature; something took the 1 damage.
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == devil.Id);
    }

    [Fact]
    public void A_loyalty_option_shows_its_cost_once()
    {
        var game = InMain();
        var lukka = Put(game, Cards.Named("Lukka, Coppercoat Outcast"), P0);
        game.Emit(new CountersChanged(lukka, "Loyalty", 5));
        var labels = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == lukka).Select(x => x.Text).ToList();
        Assert.NotEmpty(labels);
        Assert.All(labels, x => Assert.DoesNotContain("] [", x));
        Assert.Contains(labels, x => x.Contains("[+1] exile the top three", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Narcomoeba_milled_may_enter_the_battlefield()
    {
        var game = InMain();
        var moeba = Put(game, Cards.Named("Narcomoeba"), P0, Zone.Library);
        game.MoveToZone(moeba, Zone.Graveyard, P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(moeba).Zone);
    }
}
