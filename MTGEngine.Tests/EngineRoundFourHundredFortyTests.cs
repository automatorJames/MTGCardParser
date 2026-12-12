using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty (override batch 329): Firestorm Phoenix - dying, it returns to its owner's hand instead, and
/// can't be played until their next turn.
/// </summary>
public sealed class EngineRoundFourHundredFortyTests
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

    // Bolts what it's told to; notes the turns on which the phoenix could be cast.
    sealed class Watcher : IDecisionMaker
    {
        public ObjectId Phoenix, Target;
        public readonly HashSet<int> Castable = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction choose && choose.Options.OfType<CastSpell>().Any(x => x.Card == Phoenix))
                Castable.Add(state.Turn);
            return decision switch
            {
                ChooseTargets targets when targets.Candidates.Any(x => x.IsObject && x.Object == Target) => DecisionResponse.Of([TargetRef.Of(Target)]),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseAttackers => DecisionResponse.Of(ImmutableList<ObjectId>.Empty),
                ChooseBlockers => new DecisionResponse(Blocks: []),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static (Game Game, Watcher You, ObjectId Phoenix) Bolted()
    {
        var you = new Watcher();
        var game = Started(you, new Watcher());
        var phoenix = Put(game, Cards.Named("Firestorm Phoenix"), 0);
        you.Phoenix = you.Target = phoenix;
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Cast(game, bolt);
        return (game, you, phoenix);
    }

    [Fact]
    public void DyingItReturnsToItsOwnersHand()
    {
        var (game, _, phoenix) = Bolted();

        Assert.Equal(Zone.Hand, game.State.Object(phoenix).Zone);
    }

    [Fact]
    public void ItCantBeCastUntilYourNextTurn()
    {
        var (game, you, phoenix) = Bolted();
        var turn = game.State.Turn;

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == phoenix);
        game.PlayTurn(P1);
        game.PlayTurn(P0);

        Assert.Contains(turn + 2, you.Castable);
    }
}
