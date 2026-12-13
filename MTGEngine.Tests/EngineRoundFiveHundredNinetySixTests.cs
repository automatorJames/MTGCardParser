using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-six (override batch 484): Holy Frazzle-Cannon - when the equipped creature attacks, a +1/+1
/// counter on it and on each other creature you control that shares a creature type with it.
/// </summary>
public sealed class EngineRoundFiveHundredNinetySixTests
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

    static int Counters(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void TheAttackerAndItsKinGetCounters()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var cannon = Put(game, Cards.Named("Invasion of New Capenna // Holy Frazzle-Cannon"), 0);
        Settle(game);
        game.Transform(cannon, toBack: true);
        Settle(game);
        var knight = Put(game, Creature("Knight", "{1}{W}", 2, 2, "Human", "Knight"), 0);
        var cleric = Put(game, Creature("Cleric", "{1}{W}", 1, 1, "Human", "Cleric"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var theirs = Put(game, Creature("Rival", "{1}{W}", 2, 2, "Human"), 1);
        Settle(game);
        game.Emit(new Attached(cannon, knight));
        game.Emit(new AttackersDeclared(P0, [knight]));
        Settle(game);

        Assert.Equal(1, Counters(game, knight));
        Assert.Equal(1, Counters(game, cleric));
        Assert.Equal(0, Counters(game, bear));
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void AnUnequippedAttackerGetsNone()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var cannon = Put(game, Cards.Named("Invasion of New Capenna // Holy Frazzle-Cannon"), 0);
        Settle(game);
        game.Transform(cannon, toBack: true);
        Settle(game);
        var knight = Put(game, Creature("Knight", "{1}{W}", 2, 2, "Human", "Knight"), 0);
        var cleric = Put(game, Creature("Cleric", "{1}{W}", 1, 1, "Human", "Cleric"), 0);
        Settle(game);
        game.Emit(new Attached(cannon, cleric));
        game.Emit(new AttackersDeclared(P0, [knight]));
        Settle(game);

        Assert.Equal(0, Counters(game, knight));
        Assert.Equal(0, Counters(game, cleric));
    }
}
