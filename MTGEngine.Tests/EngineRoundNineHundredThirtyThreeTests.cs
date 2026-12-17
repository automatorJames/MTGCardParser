namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-three, from a harness playtest: Rishadan Port, a player's only land, paid the {1} of
/// its own "{1}, {T}: tap target land" with its own mana, then tapped again for the {T}.
/// </summary>
public sealed class EngineRoundNineHundredThirtyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.Object is { } id && state.Object(id)?.Controller != decision.Player).Take(1)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Rishadan_port_cant_pay_its_own_mana_for_its_tap_ability(bool anotherLand, bool offered)
    {
        var game = Started();
        var port = Put(game, Cards.Named("Rishadan Port"), P0);
        if (anotherLand)
            Put(game, Cards.Basic("Island"), P0);
        var theirs = Put(game, Cards.Basic("Forest"), P1);
        var activation = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == port && !x.Text.StartsWith("{T}: Add", StringComparison.Ordinal) && x.Text.Contains("Tap target land"));
        Assert.Equal(offered, activation is not null);
        if (activation is null)
            return;
        game.Take(activation, P0);
        game.ResolveStack();
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped));
    }
}
