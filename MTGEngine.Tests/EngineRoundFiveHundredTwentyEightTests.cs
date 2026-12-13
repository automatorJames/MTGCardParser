using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and twenty-eight (override batch 416): Master of the Hunt - Wolves of the Hunt tokens with "bands with other
/// creatures named Wolves of the Hunt": those so named attack as one band.
/// </summary>
public sealed class EngineRoundFiveHundredTwentyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    [Fact]
    public void TheWolvesBand()
    {
        var game = Started(new GreedyAgent(attacks: true), new PassiveAgent());
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var master = Put(game, Cards.Named("Master of the Hunt"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Settle(game);
        for (var i = 0; i < 2; i++)
        {
            game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == master), P0);
            Settle(game);
        }
        var wolves = game.State.Battlefield.Where(x => x.Card.Name == "Wolves of the Hunt").Select(x => x.Id).ToList();
        Assert.Equal(2, wolves.Count);
        game.Emit(new SummoningSicknessCleared(P0));

        game.PlayTurn(P0);

        var band = Assert.Single(game.Log.OfType<BandFormed>()).Members;
        Assert.Equal(wolves.Select(x => x.Value).Order(), band.Select(x => x.Value).Order());
        Assert.DoesNotContain(bear, band);
    }

    [Fact]
    public void NotByNameAlone()
    {
        var game = Started(new GreedyAgent(attacks: true), new PassiveAgent());
        Put(game, Creature("Wolves of the Hunt", "{1}{G}", 1, 1, "Wolf"), 0);
        Put(game, Creature("Wolves of the Hunt", "{1}{G}", 1, 1, "Wolf"), 0);
        Settle(game);

        game.PlayTurn(P0);

        Assert.NotEmpty(game.Log.OfType<AttackersDeclared>());
        Assert.Empty(game.Log.OfType<BandFormed>());
    }
}
