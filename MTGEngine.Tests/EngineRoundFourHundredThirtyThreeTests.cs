using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty-three (override batch 322): Don &amp; Raph, Hard Science - attacking gives the next noncreature
/// spell you cast this turn affinity for artifacts.
/// </summary>
public sealed class EngineRoundFourHundredThirtyThreeTests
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

    sealed class Attacker : IDecisionMaker
    {
        public ImmutableList<ObjectId> Attack = [];
        public Action AfterCombat;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction && state.Step == Step.Main2 && AfterCombat is { } act)
            {
                AfterCombat = null;
                act();
            }
            return decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
                ChooseBlockers => new DecisionResponse(Blocks: []),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    // The cost of each card in hand as the second main phase begins, after Don & Raph did or didn't attack, with three artifacts.
    static Dictionary<string, int> CostsAfterCombat(bool attack)
    {
        var you = new Attacker();
        var game = Started(you, new Attacker());
        var turtles = Put(game, Cards.Named("Don & Raph, Hard Science"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Darksteel Relic"), 0);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        if (attack)
            you.Attack = [turtles];
        Dictionary<string, int> costs = [];
        you.AfterCombat = () =>
        {
            foreach (var id in new[] { divination, bears })
            {
                var obj = game.State.Object(id);
                costs[obj.Card.Name] = game.CostToCast(obj, P0, obj.Card.ManaCost, null).ManaValue;
            }
        };
        Settle(game);
        game.PlayTurn(P0);
        return costs;
    }

    [Fact]
    public void TheNextNoncreatureSpellCostsOneLessPerArtifact()
    {
        var costs = CostsAfterCombat(attack: true);

        // Divination is {2}{U}: three artifacts take off the {2}, not the {U}.
        Assert.Equal(1, costs["Divination"]);
    }

    [Fact]
    public void NotCreatureSpells()
    {
        var costs = CostsAfterCombat(attack: true);

        Assert.Equal(2, costs["Grizzly Bears"]);
    }

    [Fact]
    public void NothingWithoutAttacking()
    {
        var costs = CostsAfterCombat(attack: false);

        Assert.Equal(3, costs["Divination"]);
    }
}
