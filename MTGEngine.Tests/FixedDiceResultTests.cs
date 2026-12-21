using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// The Endeavor cycle: "roll two d12 and choose one result. {this} deals damage equal to that result to each creature. Then create
/// a number of treasure tokens equal to the other result." The caster keeps one die as "that result"; the other die is "the other
/// result".
/// </summary>
public sealed class FixedDiceResultTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class PickingAgent(int pick) : IDecisionMaker
    {
        public List<ImmutableList<string>> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseOne one when one.Prompt == "Choose one result":
                    Offered.Add(one.Options);
                    return new DecisionResponse(pick);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseNumber asked:
                    return new DecisionResponse(Number: asked.Max);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, int power, int toughness) =>
        new(name, ManaCost.Parse("{1}"), [], ["Creature"], ["Bear"], power, toughness, null, [], [], []);

    static (Game Game, PickingAgent Agent) Started(int pick)
    {
        var agent = new PickingAgent(pick);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, agent);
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

    static void Cast(Game game, string name, int lands, string land)
    {
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static int Treasures(Game game) => game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0 && x.Card.Subtypes.Contains("Treasure"));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TheChosenDieIsThatResultAndTheOtherDieIsTheOtherResult(int pick)
    {
        var (game, agent) = Started(pick);

        Cast(game, "Reckless Endeavor", 7, "Mountain");

        var offered = Assert.Single(agent.Offered).Select(int.Parse).ToList();
        Assert.Equal(2, offered.Count);
        Assert.Equal(offered[pick], game.LastDieRoll);
        Assert.Equal(offered[1 - pick], game.OtherDieRoll);
        Assert.Equal(offered[1 - pick], Treasures(game));
    }

    [Fact]
    public void ThatResultBoundsWhatIsDestroyedAndTheOtherCountsTheKnights()
    {
        var (game, agent) = Started(1);
        var small = Put(game, Creature("Small", 0, 1), 1);
        var huge = Put(game, Creature("Huge", 7, 7), 1);

        Cast(game, "Valiant Endeavor", 6, "Plains");

        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == huge);
        Assert.Contains(game.State.Battlefield, x => x.Id == small);
        Assert.Equal(game.OtherDieRoll, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Knight")));
    }

    [Fact]
    public void TheOtherResultCountsTheBasicLandsSearchedFor()
    {
        var (game, _) = Started(0);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var landsBefore = game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Types.Contains("Land"));

        Cast(game, "Wild Endeavor", 6, "Forest");

        Assert.Equal(game.LastDieRoll, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Beast")));
        Assert.Equal(landsBefore + 6 + game.OtherDieRoll, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Types.Contains("Land")));
        Assert.True(game.LastDieRoll >= game.OtherDieRoll);
    }
}
