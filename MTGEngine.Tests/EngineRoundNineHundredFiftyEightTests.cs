namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-eight, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredFiftyEightTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                ChooseOne one when one.Options.Any(x => x.Contains("life", StringComparison.OrdinalIgnoreCase)) => DecisionResponse.Choose(one.Options.ToList().FindIndex(x => x.Contains("life", StringComparison.OrdinalIgnoreCase))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void Valiant_triggers_once_when_two_triggers_target_it_together()
    {
        var game = Started();
        var challenger = Put(game, Cards.Named("Emberheart Challenger"), P0);
        Put(game, Cards.Named("Manifold Mouse"), P0);
        Put(game, Cards.Named("Manifold Mouse"), P0);
        var exiled = game.State.Objects.Values.Count(x => x.Zone == Zone.Exile);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.ResolveStack();
        Assert.Equal(exiled + 1, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Owner == P0));
        Assert.Equal(Zone.Battlefield, game.State.Object(challenger)!.Zone);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Land_grant_is_free_with_no_land_in_hand(bool landInHand, bool offered)
    {
        var game = Started();
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library, P0);
        Put(game, Cards.Named("Hill Giant"), P0, Zone.Hand);
        if (landInHand)
            Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
        var grant = Put(game, Cards.Named("Land Grant"), P0, Zone.Hand);
        Assert.Equal(offered, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == grant));
    }

    [Fact]
    public void Toshiros_first_chapter_chooses_a_mode()
    {
        var game = Started();
        var life = game.State.Player(P0).Life;
        var saga = Put(game, Cards.Named("Life of Toshiro Umezawa // Memory of Toshiro"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == saga), P0);
        game.ResolveStack();
        Assert.Equal(life + 2, game.State.Player(P0).Life);
    }
}
