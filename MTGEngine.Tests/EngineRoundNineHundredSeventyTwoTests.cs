namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-two, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool more) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, Math.Min(1, targets.Max)))),
                YesNo => new DecisionResponse(Yes: more),
                ChooseOne => new DecisionResponse(0),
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
    public void Escalate_discards_a_card_for_each_mode_beyond_the_first(bool more)
    {
        // Two modes of Collective Brutality chosen, and no card was discarded for the second.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(more), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library, P0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P1);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        var brutality = Put(game, Cards.Named("Collective Brutality"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == brutality), P0);
        // One card to discard: two modes at most, however many are wanted.
        var modes = game.Log.OfType<ModesChosen>().Last().Modes.Count;
        Assert.Equal(more ? 2 : 1, modes);
        Assert.Equal(more ? Zone.Graveyard : Zone.Hand, game.State.Object(bears).Zone);
    }
}
