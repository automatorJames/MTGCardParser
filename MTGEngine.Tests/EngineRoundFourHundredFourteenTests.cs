using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fourteen (override batch 303): Detection Tower - until end of turn, your opponents and their creatures
/// with hexproof can be your targets as though they didn't have hexproof.
/// </summary>
public sealed class EngineRoundFourHundredFourteenTests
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
        public List<TargetRef> Offered = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Offered.AddRange(targets.Candidates);
                return DecisionResponse.Of(targets.Candidates.Take(1));
            }
            return decision is YesNo ? new DecisionResponse(Yes: true) : decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    /// <summary>What a Lightning Bolt may target, the tower used first or not.</summary>
    static (Recorder Me, ObjectId Ogre, ObjectId Aegis, Game Game) BoltTargets(bool tower)
    {
        var me = new Recorder();
        var game = Started(me);
        var detection = Put(game, Cards.Named("Detection Tower"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3) with { Keywords = ["Hexproof"] }, 1);
        var aegis = Put(game, Cards.Named("Aegis of the Gods"), 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        if (tower)
        {
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(a => a.Source == detection && a.Index == 1), P0);
            Settle(game);
        }
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == bolt), P0);
        return (me, ogre, aegis, game);
    }

    [Fact]
    public void TheTowerOpensThemUp()
    {
        var (me, ogre, aegis, _) = BoltTargets(tower: true);

        Assert.Contains(TargetRef.Of(ogre), me.Offered);
        Assert.Contains(TargetRef.Of(P1), me.Offered);
        Assert.Contains(TargetRef.Of(aegis), me.Offered);
    }

    [Fact]
    public void WithoutItHexproofHolds()
    {
        var (me, ogre, aegis, _) = BoltTargets(tower: false);

        Assert.DoesNotContain(TargetRef.Of(ogre), me.Offered);
        Assert.DoesNotContain(TargetRef.Of(P1), me.Offered);
        Assert.Contains(TargetRef.Of(aegis), me.Offered);
    }
}
