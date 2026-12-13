using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and forty-four (override batch 432): Hypergenesis - Eureka's process, each player in turn putting an artifact,
/// creature, enchantment or land card from hand onto the battlefield until no one does; planeswalkers and battles stay in hand.
/// </summary>
public sealed class EngineRoundFiveHundredFortyFourTests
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

    [Fact]
    public void EachPutsUntilNoOneDoes()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        foreach (var card in game.State.InZone(Zone.Hand, P0).Concat(game.State.InZone(Zone.Hand, P1)).ToList())
            game.MoveToZone(card.Id, Zone.Library, card.Owner);
        var bearA = Put(game, Creature("Bear A", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var bearB = Put(game, Creature("Bear B", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), 1, Zone.Hand);
        var walker = Put(game, Cards.Named("Ajani Goldmane"), 0, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var genesis = Put(game, Cards.Named("Hypergenesis"), 0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(genesis, P0, game.State.Object(genesis).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == genesis), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bearA).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bearB).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(forest).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(walker).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
    }
}
