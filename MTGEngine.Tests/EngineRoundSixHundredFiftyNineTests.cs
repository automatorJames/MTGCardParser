using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-nine (override batch 547): Chaotic Transformation - exiles up to one permanent of each type; for each,
/// its controller reveals until a card sharing a card type with it and puts that card onto the battlefield.
/// </summary>
public sealed class EngineRoundSixHundredFiftyNineTests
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

    // Aims at the other player's permanents.
    sealed class AtThem(PlayerId me) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Where(x => !x.IsObject || state.Object(x.Object.Value)?.Controller != me).Take(t.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void EachExiledPermanentIsReplacedByOneOfItsType()
    {
        var game = Started(new AtThem(P0), new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var chaos = Put(game, Cards.Named("Chaotic Transformation"), 0, Zone.Hand);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        var island = Put(game, Cards.Basic("Island"), 1);
        foreach (var seeded in game.State.Player(P1).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P1);
        var cub = Put(game, Creature("Cub", "{G}", 1, 1), 1, Zone.Library);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Divination"), 1, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 1, Zone.Library);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Divination"), 1, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == chaos), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(island).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(forest).Zone);
        Assert.Equal(P1, game.State.Object(cub).Controller);
        Assert.Equal(6, game.State.Player(P1).Library.Count);
        Assert.Equal(6, game.State.Battlefield.Count(x => x.Controller == P0));
    }
}
