using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fifteen (override batch 304): Nowhere to Run - your opponents' creatures can be targeted as though they
/// didn't have hexproof, and their ward abilities don't trigger.
/// </summary>
public sealed class EngineRoundFourHundredFifteenTests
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
        public ObjectId? Want;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Offered.AddRange(targets.Candidates);
                var pick = targets.Candidates.Where(x => Want is { } w && x == TargetRef.Of(w)).DefaultIfEmpty(targets.Candidates[0]).First();
                return DecisionResponse.Of([pick]);
            }
            return decision is YesNo ? new DecisionResponse(Yes: true) : decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    static Game Ready(bool nowhere, CardDefinition theirs, Recorder me, out ObjectId creature, out ObjectId bolt)
    {
        var game = Started(me);
        if (nowhere)
            Put(game, Cards.Named("Nowhere to Run"), 0);
        // One Mountain: the bolt, and nothing left for ward's {2}.
        Put(game, Cards.Basic("Mountain"), 0);
        creature = Put(game, theirs, 1);
        me.Want = creature;
        bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        return game;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HexproofGivesWay(bool nowhere)
    {
        var me = new Recorder();
        var game = Ready(nowhere, Creature("Ogre", "{2}{R}", 3, 3) with { Keywords = ["Hexproof"] }, me, out var ogre, out var bolt);

        Cast(game, bolt);

        Assert.Equal(nowhere, me.Offered.Contains(TargetRef.Of(ogre)));
        Assert.Equal(nowhere ? Zone.Graveyard : Zone.Battlefield, game.State.Object(ogre).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WardDoesntTrigger(bool nowhere)
    {
        var me = new Recorder();
        var game = Ready(nowhere, Cards.Named("Hexbane Tortoise"), me, out var tortoise, out var bolt);

        Cast(game, bolt);

        // Without it, ward counters the bolt (its {2} can't be paid).
        Assert.Equal(nowhere ? Zone.Graveyard : Zone.Battlefield, game.State.Object(tortoise).Zone);
    }
}
