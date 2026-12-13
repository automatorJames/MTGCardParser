using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and fifty-four (override batch 442): The Eagles Are Coming! - a creature you own bounced (any number, kicked),
/// and at the next upkeep a 4/4 flying Bird Soldier for each one returned.
/// </summary>
public sealed class EngineRoundFiveHundredFiftyFourTests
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

    sealed class Kicks(bool kick) : IDecisionMaker
    {
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: kick),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name.StartsWith("Bear") == true).Take(targets.Max)),
            _ => eager.Decide(state, decision),
        };
    }

    static (Game Game, ObjectId[] Bears) Cast(bool kick)
    {
        var game = Started(new Kicks(kick), new PassiveAgent());
        var bears = new[] { Put(game, Creature("Bear A", "{1}{G}", 2, 2, "Bear"), 0), Put(game, Creature("Bear B", "{1}{G}", 2, 2, "Bear"), 0) };
        Settle(game);
        var eagles = Put(game, Cards.Named("The Eagles Are Coming!"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 10));
        var cast = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == eagles).ToList();
        game.Take(cast.First(), P0);
        Settle(game);
        return (game, bears);
    }

    static int Birds(Game game) => game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0 && Characteristics.Of(game.State, x).Subtypes.Contains("Bird"));

    [Fact]
    public void KickedAllComeBackAsBirds()
    {
        var (game, bears) = Cast(kick: true);

        Assert.All(bears, x => Assert.Equal(Zone.Hand, game.State.Object(x).Zone));
        Assert.Equal(0, Birds(game));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(2, Birds(game));
        Assert.True(game.State.Battlefield.Where(x => x.IsToken).All(x => Characteristics.Of(game.State, x).HasKeyword("Flying")));
    }

    [Fact]
    public void UnkickedOneBird()
    {
        var (game, bears) = Cast(kick: false);

        Assert.Single(bears, x => game.State.Object(x).Zone == Zone.Hand);
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(1, Birds(game));
    }
}
