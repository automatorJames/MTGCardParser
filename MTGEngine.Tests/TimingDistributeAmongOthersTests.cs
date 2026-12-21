using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Distribute x +1/+1 counters among any number of other target creatures you control" (Broodlord), "at the beginning of each end
/// step, if you gained life this turn, distribute up to that many +1/+1 counters among any number of other target creatures and/or
/// artifacts" (Lathiel, the Bounteous Dawn): the source isn't among the targets. And "investigate four times" (Carnage Interpreter).
/// </summary>
public sealed class TimingDistributeAmongOthersTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static int PlusOnes(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void Broodlord_puts_x_counters_on_the_others()
    {
        var game = Started();
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var broodlord = Put(game, Cards.Named("Broodlord"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == broodlord), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(broodlord).Zone);
        Assert.Equal(2, PlusOnes(game, broodlord));
        Assert.Equal(2, PlusOnes(game, bear));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(0, 0)]
    public void Lathiel_spreads_the_life_gained_among_the_others(int gained, int counters)
    {
        var game = Started();
        var lathiel = Put(game, Cards.Named("Lathiel, the Bounteous Dawn"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        if (gained > 0)
            game.Emit(new LifeChanged(P0, gained, "test"));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(counters, PlusOnes(game, bear));
        Assert.Equal(0, PlusOnes(game, lathiel));
    }

    [Fact]
    public void Carnage_interpreter_investigates_four_times()
    {
        var game = Started();
        Put(game, Cards.Named("Carnage Interpreter"), 0);
        Settle(game);

        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Clue")));
    }
}
