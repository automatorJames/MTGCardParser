using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-nine, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredFiftyNineTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public List<ChooseOne> Modes { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                Modes.Add(one);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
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
    public void Profane_commands_return_mode_is_offered_for_x()
    {
        var me = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic(i < 3 ? "Swamp" : "Mountain"), P0);
        Put(game, Cards.Named("Hill Giant"), P0, Zone.Graveyard);
        var command = Put(game, Cards.Named("Profane Command"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == command);
        game.Take(cast, P0);
        var modes = me.Modes.FirstOrDefault(x => x.Options.Count > 1);
        Assert.NotNull(modes);
        Assert.Contains(modes.Options, x => x.Contains("return", StringComparison.OrdinalIgnoreCase));
    }

    static readonly PlayerId P1 = new(1);

    [Fact]
    public void A_rollout_won_sooner_scores_above_one_won_later_or_left_unfinished()
    {
        // At 1 life with no creatures, the bot attacked with nothing: attacking and passing (winning a turn later) both rolled out as 100%.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var now = game.State.Turn;
        var wonNow = SearchAgent.Outcome(game.State with { Over = true, Winner = P0 }, now, P0, 1);
        var wonLater = SearchAgent.Outcome(game.State with { Over = true, Winner = P0, Turn = now + 2 }, now, P0, 1);
        var unfinished = SearchAgent.Outcome(game.State with { Turn = now + 3 }, now, P0, 1);
        var lostLater = SearchAgent.Outcome(game.State with { Over = true, Winner = P1, Turn = now + 2 }, now, P0, 0);
        var lostNow = SearchAgent.Outcome(game.State with { Over = true, Winner = P1 }, now, P0, 0);
        Assert.True(wonNow > wonLater && wonLater > unfinished, $"{wonNow} {wonLater} {unfinished}");
        Assert.True(lostLater > lostNow);
        Assert.True(wonLater - unfinished < SearchAgent.WaitingWorth);
    }
}
