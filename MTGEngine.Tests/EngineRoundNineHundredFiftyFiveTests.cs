using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-five, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredFiftyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public int X { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber => new DecisionResponse(Number: X),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, Agent Agent) Started()
    {
        var agent = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, agent);
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield, int player = 0)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hydroid_krasis_cast_trigger_fires_after_a_trip_through_the_graveyard(bool fromGraveyard)
    {
        // "When you cast this spell, you gain half x life and draw half x cards."
        var (game, agent) = Started();
        agent.X = 4;
        foreach (var basic in new[] { "Island", "Forest", "Forest", "Forest", "Forest", "Forest" })
            Put(game, Cards.Basic(basic));
        var krasis = Put(game, Cards.Named("Hydroid Krasis"), fromGraveyard ? Zone.Graveyard : Zone.Hand);
        if (fromGraveyard)
            game.MoveToZone(krasis, Zone.Hand, P0);
        var (life, hand) = (game.P0().Life, game.P0().Hand.Count);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == krasis), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.True(life + 2 == game.P0().Life, string.Join(" | ", game.Log.Skip(game.Log.Count - 40).Select(e => e.GetType().Name + (e is ChoiceRecorded c ? ":" + c.Value : ""))));
        Assert.Equal(hand - 1 + 2, game.P0().Hand.Count);
    }
    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Battlefield)]
    public void Find_offers_a_creature_card_put_into_the_graveyard(Zone from)
    {
        // "Return up to two target creature cards from your graveyard to your hand": Hydroid Krasis milled by explore, or died.
        var (game, _) = Started();
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var krasis = Put(game, Cards.Named("Hydroid Krasis"), from);
        game.MoveToZone(krasis, Zone.Graveyard, P0);
        var find = Put(game, Cards.Named("Find // Finality"), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == find), P0);
        Assert.Contains(TargetRef.Of(krasis), game.State.Stack.Single().Targets);
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(krasis).Zone);
    }
    [Fact]
    public void Hydroid_krasis_on_the_battlefield_doesnt_trigger_on_other_spells()
    {
        var (game, _) = Started();
        Put(game, Cards.Named("Hydroid Krasis"));
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), Zone.Hand);
        var (life, hand) = (game.P0().Life, game.P0().Hand.Count);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(life, game.P0().Life);
        Assert.Equal(hand - 1, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(1, 2, 1)]
    [InlineData(0, 1, 0)]
    public void Callous_sell_sword_counts_only_its_controllers_creatures_that_died(int mine, int theirs, int counters)
    {
        // "This creature enters with a +1/+1 counter on it for each creature that died under your control this turn."
        var (game, _) = Started();
        for (var i = 0; i < mine; i++)
            game.MoveToZone(Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2)), Zone.Graveyard, P0);
        for (var i = 0; i < theirs; i++)
            game.MoveToZone(Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), player: 1), Zone.Graveyard, P1);
        var sword = Put(game, Cards.Named("Callous Sell-Sword // Burn Together"));
        Assert.Equal(counters, game.State.Object(sword).CountersOf("+1/+1"));
    }

    [Fact]
    public void Lost_in_the_maze_stuns_only_the_creatures_its_controller_doesnt_control()
    {
        // "Tap x target creatures. Put a stun counter on each of those creatures you don't control."
        var (game, agent) = Started();
        agent.X = 2;
        var mine = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), player: 1);
        foreach (var basic in new[] { "Island", "Island", "Island", "Island" })
            Put(game, Cards.Basic(basic));
        var maze = Put(game, Cards.Named("Lost in the Maze"), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == maze), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.True(game.State.Object(mine).Tapped && game.State.Object(theirs).Tapped);
        Assert.Equal(0, game.State.Object(mine).CountersOf("stun"));
        Assert.Equal(1, game.State.Object(theirs).CountersOf("stun"));
    }

    [Fact]
    public void A_loyalty_ability_is_offered_by_its_text()
    {
        // Narset of the Ancient Way's "+1: you gain 2 life. add {r}, {w}, or {u}. …" read "[+1] Sequence".
        var (game, _) = Started();
        var narset = Put(game, Cards.Named("Narset of the Ancient Way"));
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == narset).Select(x => x.Text).ToList();
        Assert.NotEmpty(offered);
        Assert.DoesNotContain(offered, x => x.Contains("Sequence"));
    }
    /// <summary>Chooses targets as the heuristic ranks them, and remembers them.</summary>
    sealed class RankingAgent : IDecisionMaker
    {
        public List<TargetRef> Chosen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                var best = HeuristicAgent.Rank(state, targets)[0].Target;
                Chosen.Add(best);
                return DecisionResponse.Of([best]);
            }
            return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    [Fact]
    public void The_bot_doesnt_aim_more_damage_at_a_creature_its_damage_on_the_stack_kills()
    {
        // Archangel of Wrath's two kicker triggers both went at a 1/1: the second one fizzled.
        var agent = new RankingAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Mountain"));
        Put(game, Cards.Basic("Mountain"));
        var elf = Put(game, Cards.Vanilla("Elf", "{G}", 1, 1), player: 1);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), player: 1);
        var first = Put(game, Cards.Named("Shock"), Zone.Hand);
        var second = Put(game, Cards.Named("Shock"), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Assert.True(agent.Chosen[0].IsObject);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == second), P0);
        Assert.NotEqual(agent.Chosen[0], agent.Chosen[1]);
        _ = elf;
    }
}
