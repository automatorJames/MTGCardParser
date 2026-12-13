using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirty (override batch 418): Suncleanser - all counters off a creature, which can't have counters put on it
/// while Suncleanser remains; or an opponent's counters off, and none for them while it remains.
/// </summary>
public sealed class EngineRoundFiveHundredThirtyTests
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

    sealed class Moded(int mode, Func<GameState, TargetRef, bool> aim) : IDecisionMaker
    {
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne => new DecisionResponse(mode),
            ChooseTargets targets when targets.Candidates.FirstOrDefault(x => aim(state, x)) is { } aimed => DecisionResponse.Of([aimed]),
            _ => eager.Decide(state, decision),
        };
    }

    static int PlusOnes(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void ACreaturesCountersOffAndNoneWhileItRemains()
    {
        var game = Started(new Moded(0, (state, x) => x.IsObject && state.Object(x.Object.Value)?.Card.Name == "Bear"), new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2, P1));
        var cleanser = Put(game, Cards.Named("Suncleanser"), 0);
        Settle(game);
        Assert.Equal(0, PlusOnes(game, bear));

        game.Emit(new CountersChanged(bear, "+1/+1", 1, P1));
        Assert.Equal(0, PlusOnes(game, bear));

        game.MoveToZone(cleanser, Zone.Graveyard, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P1));
        Assert.Equal(1, PlusOnes(game, bear));
    }

    [Fact]
    public void AnOpponentsCountersOffAndNoneWhileItRemains()
    {
        var game = Started(new Moded(1, (state, x) => !x.IsObject), new PassiveAgent());
        game.Emit(new PoisonChanged(P1, 3));
        game.Emit(new EnergyChanged(P1, 2));
        var cleanser = Put(game, Cards.Named("Suncleanser"), 0);
        Settle(game);
        Assert.Equal(0, game.State.Player(P1).Poison);
        Assert.Equal(0, game.State.Player(P1).Energy);

        game.Emit(new PoisonChanged(P1, 1));
        Assert.Equal(0, game.State.Player(P1).Poison);

        game.MoveToZone(cleanser, Zone.Graveyard, P0);
        game.Emit(new PoisonChanged(P1, 1));
        Assert.Equal(1, game.State.Player(P1).Poison);
    }
}
