using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and fifty-nine (override batch 248): Master's Manufactory - its golem-making {T} only on a turn an
/// artifact (itself or another) entered the battlefield under your control.
/// </summary>
public sealed class EngineRoundThreeHundredFiftyNineTests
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

    static (Game Game, ObjectId Manufactory) LastTurnsManufactory()
    {
        var game = Started();
        var manufactory = Put(game, Cards.Named("Master's Guide-Mural // Master's Manufactory"), 0);
        game.Emit(new Transformed(manufactory));
        game.Emit(new TurnBegan(game.State.Turn + 2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, manufactory);
    }

    static bool CanMakeAGolem(Game game, ObjectId manufactory) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Any(a => a.Source == manufactory);

    [Fact]
    public void WithNoArtifactEnteringThisTurnItCantBeActivated()
    {
        var (game, manufactory) = LastTurnsManufactory();
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        game.MoveToZone(bear, Zone.Battlefield);

        Assert.False(CanMakeAGolem(game, manufactory));
    }

    [Fact]
    public void AnArtifactEnteringLetsItMakeAGolem()
    {
        var (game, manufactory) = LastTurnsManufactory();
        var trinket = Put(game, new CardDefinition("Trinket", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []), 0, Zone.Hand);
        game.MoveToZone(trinket, Zone.Battlefield);

        Assert.True(CanMakeAGolem(game, manufactory));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == manufactory), P0);
        Settle(game);
        Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Golem"));
    }
}
