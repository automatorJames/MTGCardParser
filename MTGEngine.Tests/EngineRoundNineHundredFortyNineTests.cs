namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-nine, from a Sonnet subagent playtest: Dreamshackle Geist's "at the beginning of combat on your turn, choose up to one —"
/// offered no way to choose none, so with no opposing creature the player tapped their own; crewing (Cultivator's
/// Caravan) always tapped the lowest-numbered creature, never asking which.
/// </summary>
public sealed class EngineRoundNineHundredFortyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool none, Func<ChooseTargets, IEnumerable<TargetRef>> crew = null) : IDecisionMaker
    {
        public List<string> Options { get; } = [];
        public List<ChooseTargets> Crews { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne { Prompt: "Choose a mode" } modes)
            {
                Options.AddRange(modes.Options);
                return DecisionResponse.Choose(none ? modes.Options.IndexOf(Game.NoMode) : 0);
            }
            if (decision is ChooseTargets { Prompt: var prompt } crewing && prompt.StartsWith("Tap creatures to crew") && crew is not null)
            {
                Crews.Add(crewing);
                return DecisionResponse.Of(crew(crewing));
            }
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        if (game.State.Object(id).Tapped)
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Theory]
    // Choosing no mode: nothing is tapped.
    [InlineData(true, false)]
    // Choosing "tap target creature": the one creature there is, the player's own.
    [InlineData(false, true)]
    public void Choose_up_to_one_can_choose_none(bool none, bool tapped)
    {
        var agent = new Agent(none);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), agent, new Agent(false), 0);
        var geist = Put(game, Cards.Named("Dreamshackle Geist"), P0);
        var bear = Put(game, Cards.Named("Goblin Piker"), P0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0) { game.ResolveStack(); game.CheckStateAndTriggers(); }
        Assert.Contains(Game.NoMode, agent.Options);
        Assert.Equal(tapped, game.State.Object(bear).Tapped || game.State.Object(geist).Tapped);
    }

    [Theory]
    // The one chosen is tapped, the other isn't.
    [InlineData(1, false, true)]
    [InlineData(0, true, false)]
    public void Crewing_taps_the_creatures_chosen(int chosen, bool firstTapped, bool secondTapped)
    {
        ObjectId[] crew = [];
        var agent = new Agent(false, prompt => [TargetRef.Of(crew[chosen])]);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), agent, new Agent(false), 0);
        var heart = Put(game, Cards.Named("Heart of Kiran"), P0);
        crew = [Put(game, Cards.Named("Hill Giant"), P0), Put(game, Cards.Named("Hill Giant"), P0)];
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == heart), P0);
        Assert.Single(agent.Crews);
        Assert.Equal(firstTapped, game.State.Object(crew[0]).Tapped);
        Assert.Equal(secondTapped, game.State.Object(crew[1]).Tapped);
    }

    [Fact]
    public void Crewing_tops_up_a_choice_short_of_the_power()
    {
        // Two Goblin Pikers (2 power each) for crew 3: one chosen isn't enough, so the other is tapped too.
        ObjectId[] crew = [];
        var agent = new Agent(false, prompt => [TargetRef.Of(crew[0])]);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), agent, new Agent(false), 0);
        var heart = Put(game, Cards.Named("Heart of Kiran"), P0);
        crew = [Put(game, Cards.Named("Goblin Piker"), P0), Put(game, Cards.Named("Goblin Piker"), P0)];
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == heart), P0);
        Assert.All(crew, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Single(game.Log.OfType<BecameCrewed>());
    }
}
