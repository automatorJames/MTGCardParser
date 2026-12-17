using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-two, from Sonnet subagent playtests: Souls of the Lost's "as an additional cost,
/// discard a card or sacrifice a permanent" offered two options both named "ActionCost"; Chalice of the Void couldn't
/// have X 1 with Lotus Petal and Simian Spirit Guide (a mana ability used from the hand wasn't a source); the bot tapped
/// Aether Vial with nothing in hand to put onto the battlefield.
/// </summary>
public sealed class EngineRoundNineHundredFiftyTwoTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public List<string> Options { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne { Prompt: "Choose an additional cost" } costs)
                Options.AddRange(costs.Options);
            return decision switch
            {
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseOne => DecisionResponse.Choose(0),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Fact]
    public void An_additional_cost_choice_names_each_action()
    {
        var agent = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), agent, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var souls = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(souls, Cards.Named("Souls of the Lost"), P0, P0, Zone.Hand)));
        foreach (var _ in Enumerable.Range(0, 2))
        {
            var swamp = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(swamp, Cards.Basic("Swamp"), P0, P0, Zone.Hand)));
            game.MoveToZone(swamp, Zone.Battlefield, P0);
        }
        // A card to discard besides.
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Cards.Basic("Swamp"), P0, P0, Zone.Hand)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == souls), P0);
        Assert.Equal(2, agent.Options.Count);
        Assert.Contains(agent.Options, x => x.StartsWith("Discard", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(agent.Options, x => x.StartsWith("Sacrifice", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    // Lotus Petal and Simian Spirit Guide: {2} between them, so Chalice of the Void's {X}{X} can have X 1.
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Chalice_of_the_void_offers_the_x_its_sources_pay_for(bool petal, bool guide, int maxX)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), new Agent(), new Agent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Card(string name, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        var chalice = Card("Chalice of the Void", Zone.Hand);
        if (petal)
            Card("Lotus Petal", Zone.Battlefield);
        if (guide)
            Card("Simian Spirit Guide", Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == chalice);
        Assert.NotNull(cast);
        Assert.Equal(maxX, cast.MaxX);
        if (maxX == 0)
            return;
        // Cast for X 1: the Spirit Guide exiled for its {r}, the Petal sacrificed, a charge counter on Chalice.
        game.Take(cast, P0);
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(chalice).CountersOf("charge"));
        Assert.Contains(game.State.Player(P0).Exile, x => game.State.Object(x).Card.Name == "Simian Spirit Guide");
    }

    [Theory]
    // Two charge counters and a two-drop creature in hand: worth tapping.
    [InlineData(2, "Goblin Piker", false)]
    // One counter and only a two-drop in hand: nothing it could put in.
    [InlineData(1, "Goblin Piker", true)]
    // A land in hand: nothing.
    [InlineData(2, "Swamp", true)]
    public void Aether_vial_isnt_tapped_with_nothing_to_put_in(int counters, string inHand, bool pointless)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), new Agent(), new Agent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        var vial = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(vial, Cards.Named("Aether Vial"), P0, P0, Zone.Hand)));
        game.MoveToZone(vial, Zone.Battlefield, P0);
        game.Emit(new CountersChanged(vial, "charge", counters));
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), inHand == "Swamp" ? Cards.Basic(inHand) : Cards.Named(inHand), P0, P0, Zone.Hand)));
        var tap = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vial);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, tap));
    }
}
