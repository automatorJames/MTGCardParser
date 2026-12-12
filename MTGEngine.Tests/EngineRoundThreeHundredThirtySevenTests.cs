using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and thirty-seven (override batch 226): Mindblaze - a nonland card name and a number (1 or more)
/// chosen, the target player's library revealed, 8 damage on exactly that many cards with the name, then a shuffle.
/// </summary>
public sealed class EngineRoundThreeHundredThirtySevenTests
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

    /// <summary>Names the number and option given; aims at the opponent; passes otherwise.</summary>
    sealed class Guesser(int number, string option) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber => new DecisionResponse(Number: number),
                ChooseOne one => new DecisionResponse(Math.Max(0, one.Options.ToList().IndexOf(option))),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.Player == targets.Player ? 1 : 0).Take(Math.Max(1, targets.Min))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static int Blaze(int number)
    {
        var game = Started(new Guesser(number, "Grizzly"));
        // Our own Grizzly, so the name is one we know; two in the opponent's library.
        Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 1, Zone.Library);
        Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 1, Zone.Library);
        var blaze = Put(game, Cards.Named("Mindblaze"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 6));
        Cast(game, blaze);
        return game.State.Player(P1).Life;
    }

    [Fact]
    public void ExactlyTheNamedCountDealsEight() => Assert.Equal(12, Blaze(2));

    [Fact]
    public void AnyOtherCountDealsNothing()
    {
        Assert.Equal(20, Blaze(1));
        Assert.Equal(20, Blaze(3));
    }
}
