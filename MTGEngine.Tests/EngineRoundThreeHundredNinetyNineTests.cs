using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and ninety-nine (override batch 288): Lich's Mastery - for each 1 life lost, exile a permanent you control
/// or a card from your hand or graveyard.
/// </summary>
public sealed class EngineRoundThreeHundredNinetyNineTests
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

    /// <summary>Always takes the given option of a choice.</summary>
    sealed class From(int option) : IDecisionMaker
    {
        public int Asked { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne)
            {
                Asked++;
                return new DecisionResponse(option);
            }
            return new EagerAgent().Decide(state, decision);
        }
    }

    static (Game Game, From Me, List<ObjectId> Hand, List<ObjectId> Graveyard) LoseLife(int option, int life)
    {
        var me = new From(option);
        var game = Started(me);
        Put(game, Cards.Named("Lich's Mastery"), 0);
        var hand = Enumerable.Range(0, 4).Select(i => Put(game, Creature($"Hand {i}", "{2}", 2, 2), 0, Zone.Hand)).ToList();
        var graveyard = Enumerable.Range(0, 4).Select(i => Put(game, Creature($"Dead {i}", "{2}", 2, 2), 0, Zone.Graveyard)).ToList();
        Settle(game);
        game.ChangeLife(P0, -life, "loss");
        game.CheckStateAndTriggers();
        Settle(game);
        return (game, me, hand, graveyard);
    }

    static int Exiled(Game game, IEnumerable<ObjectId> ids) => ids.Count(id => game.State.Object(id).Zone == Zone.Exile);

    [Fact]
    public void ThreeLifeExilesThreeFromTheGraveyard()
    {
        var (game, me, hand, graveyard) = LoseLife(option: 2, life: 3);

        Assert.Equal(3, me.Asked);
        Assert.Equal(3, Exiled(game, graveyard));
        Assert.Equal(0, Exiled(game, hand));
    }

    [Fact]
    public void OneLifeExilesOneFromHand()
    {
        var (game, me, hand, graveyard) = LoseLife(option: 1, life: 1);

        Assert.Equal(1, me.Asked);
        Assert.Equal(1, Exiled(game, hand));
        Assert.Equal(0, Exiled(game, graveyard));
    }
}
