using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twelve (override batch 301): Jaya, Fiery Negotiator's -2 chooses its target once, as the ability
/// resolves, and the attack trigger deals its damage to that creature.
/// </summary>
public sealed class EngineRoundFourHundredTwelveTests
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

    sealed class Recorder : IDecisionMaker
    {
        public int Asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Asked++;
                return DecisionResponse.Of(targets.Candidates.Take(1));
            }
            return decision is YesNo ? new DecisionResponse(Yes: true) : decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    [Fact]
    public void TheTargetIsChosenOnceAndTakesTheDamage()
    {
        var me = new Recorder();
        var game = Started(me);
        var jaya = Put(game, Cards.Named("Jaya, Fiery Negotiator"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 5, 5), 1);
        var giant = Put(game, Creature("Giant", "{3}{R}", 5, 5), 1);
        var a = Put(game, Creature("Bear A", "{1}{G}", 2, 2), 0);
        var b = Put(game, Creature("Bear B", "{1}{G}", 2, 2), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == jaya && x.Index == 2), P0);
        Settle(game);
        Assert.Equal(1, me.Asked);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [a, b]));
        game.CheckStateAndTriggers();
        Settle(game);

        Assert.Equal(1, me.Asked);
        Assert.Equal(2, game.State.Object(ogre).Damage);
        Assert.Equal(0, game.State.Object(giant).Damage);
    }
}
