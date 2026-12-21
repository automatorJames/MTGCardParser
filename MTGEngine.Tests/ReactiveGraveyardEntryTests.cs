namespace MTGEngine.Tests;

/// <summary>
/// "Whenever this creature or another creature you control enters, if that creature entered from a graveyard or you cast it
/// from a graveyard" (Breathless Knight), "if one or more of them entered from a graveyard or was cast from a graveyard"
/// (Kotis, Sibsig Champion; Celes, Rune Knight), and Grist, Voracious Larva's "from your graveyard": any graveyard, or only
/// yours, and not a creature that came from a hand.
/// </summary>
public sealed class ReactiveGraveyardEntryTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Yes(), new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>A bear put onto the battlefield under P0's control from <paramref name="from"/>, owned by <paramref name="owner"/>.</summary>
    static ObjectId Enter(Game game, PlayerId owner, Zone from)
    {
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), owner, from);
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Settle(game);
        return bear;
    }

    [Theory]
    [InlineData(0, Zone.Graveyard, 1)]
    [InlineData(1, Zone.Graveyard, 1)] // an opponent's graveyard is a graveyard
    [InlineData(0, Zone.Hand, 0)]
    public void Breathless_knight_grows_for_a_creature_from_a_graveyard(int owner, Zone from, int counters)
    {
        var game = Started();
        var knight = Put(game, Cards.Named("Breathless Knight"), P0, Zone.Battlefield);
        Settle(game);
        Enter(game, new PlayerId(owner), from);
        Assert.Equal(counters, game.State.Object(knight).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 2)]
    [InlineData(Zone.Hand, 0)]
    public void Kotis_grows_when_a_creature_enters_from_a_graveyard(Zone from, int counters)
    {
        var game = Started();
        var kotis = Put(game, Cards.Named("Kotis, Sibsig Champion"), P0, Zone.Battlefield);
        Settle(game);
        Enter(game, P1, from);
        Assert.Equal(counters, game.State.Object(kotis).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 1)]
    [InlineData(Zone.Hand, 0)]
    public void Celes_puts_a_counter_on_each_creature_you_control(Zone from, int counters)
    {
        var game = Started();
        var celes = Put(game, Cards.Named("Celes, Rune Knight"), P0, Zone.Battlefield);
        Settle(game);
        var bear = Enter(game, P0, from);
        Assert.Equal(counters, game.State.Object(celes).CountersOf("+1/+1"));
        Assert.Equal(counters, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)] // only from your own graveyard
    public void Grist_transforms_when_a_creature_returns_from_your_graveyard(int owner, bool transforms)
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Grist, Voracious Larva // Grist, the Plague Swarm"), P0, Zone.Battlefield);
        Settle(game);
        Enter(game, new PlayerId(owner), Zone.Graveyard);
        var now = game.State.Objects.Values.Single(x => x.Card.Name.StartsWith("Grist") && x.Zone == Zone.Battlefield);
        Assert.Equal(transforms, now.Transformed);
    }

    /// <summary>The Plague Swarm's +1: the insect gets a deathtouch counter only when a black card was milled.</summary>
    [Theory]
    [InlineData("{1}{B}", 1)]
    [InlineData("{1}{G}", 0)]
    public void Plague_swarm_insect_gets_deathtouch_for_a_black_card_milled(string cost, int deathtouch)
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Grist, Voracious Larva // Grist, the Plague Swarm"), P0, Zone.Battlefield);
        Settle(game);
        Enter(game, P0, Zone.Graveyard);
        var swarm = game.State.Objects.Values.Single(x => x.Card.Name.StartsWith("Grist") && x.Zone == Zone.Battlefield);
        Assert.True(swarm.Transformed);
        for (var i = 0; i < 2; i++)
        {
            var milled = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(milled, Cards.Vanilla("Milled", cost, 1, 1), P0, P0, Zone.Hand)));
            game.MoveToZone(milled, Zone.Library, P0, position: 0);
        }
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == swarm.Id), P0);
        Settle(game);
        var insect = game.BattlefieldOf(0).Single(x => x.Card.Subtypes.Contains("Insect") && x.Card.IsToken);
        Assert.Equal(deathtouch, insect.CountersOf("deathtouch"));
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Card.Name == "Milled" && x.Zone == Zone.Graveyard));
    }
}
