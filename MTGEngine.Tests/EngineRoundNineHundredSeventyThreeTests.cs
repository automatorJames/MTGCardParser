using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-three, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventyThreeTests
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
    public void Lofty_denial_counters_unless_paid_with_or_without_a_flier(bool flier)
    {
        // With fliers, "Search didn't pay {4}", and Giant Spider resolved all the same.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), P0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), P1);
        if (flier)
            Put(game, Cards.Named("Wind Drake"), P1);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bears), P0);
        var denial = Put(game, Cards.Named("Lofty Denial"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == denial), P1);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Capricious_hellraiser_casts_a_copy_of_an_exiled_card(bool spell)
    {
        // The trigger exiled three noncreature, nonland cards and Search said yes, but no copy was made or cast.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(true), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, spell ? Cards.Named("Lightning Bolt") : Cards.Named("Grizzly Bears"), P0, Zone.Graveyard);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Capricious Hellraiser"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Empty(game.State.Player(P0).Graveyard);
        Assert.Equal(spell ? 37 : 40, game.State.Player(P0).Life + game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Moonsnare_prototype_needs_another_to_tap(bool another)
    {
        // The Prototype, Search's only artifact or creature, tapped for {C} by itself.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var prototype = Put(game, Cards.Named("Moonsnare Prototype"), P0);
        if (another)
            Put(game, Cards.Named("Ornithopter"), P0);
        Assert.Equal(another, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == prototype));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reconfigure_isnt_offered_with_nothing_to_do(bool creature)
    {
        // Search paid {2} to reconfigure Acquisition Octopus with no target, and nothing was attached.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), P0);
        var octopus = Put(game, Cards.Named("Acquisition Octopus"), P0);
        if (creature)
            Put(game, Cards.Named("Grizzly Bears"), P0);
        Assert.Equal(creature, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == octopus));
    }

    sealed class Recorder : IDecisionMaker
    {
        public List<ImmutableList<string>> Offered { get; } = [];
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                Offered.Add(one.Options);
            return decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Fact]
    public void An_or_choice_is_offered_as_printed()
    {
        // Karn, the Great Creator's [−2] offered "Sequence" and "ChangeZone".
        var recorder = new Recorder();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), recorder, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), P0);
        var minus = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == karn && x.Text.Contains("2") && !x.Text.Contains("+"));
        game.Take(minus, P0);
        game.ResolveStack();
        var labels = recorder.Offered.Last(x => x.Count == 2);
        Assert.StartsWith("Reveal an artifact card", labels[0]);
        Assert.StartsWith("Choose a face-up artifact card", labels[1]);
    }
}
