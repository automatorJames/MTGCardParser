using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and forty (override batch 428): Verdant Mastery - four basic lands found: two onto your battlefield tapped, the
/// rest into your hand, and one of them onto an opponent's battlefield tapped if the {3}{G} alternative cost was paid.
/// </summary>
public sealed class EngineRoundFiveHundredFortyTests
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

    static int Lands(Game game, PlayerId player) => game.State.Battlefield.Count(x => x.Controller == player && Characteristics.Of(game.State, x).Types.Contains("Land"));

    static Game Mastered(bool cheap)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        var mastery = Put(game, Cards.Named("Verdant Mastery"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == mastery && (c.Alternative >= 0) == cheap), P0);
        Settle(game);
        return game;
    }

    [Fact]
    public void FullCostTwoForYouTwoInHand()
    {
        var game = Mastered(cheap: false);

        Assert.Equal(8, Lands(game, P0));
        Assert.Equal(0, Lands(game, P1));
        Assert.Equal(2, game.State.Player(P0).Hand.Count(x => game.State.Object(x).Card.Name == "Forest"));
    }

    [Fact]
    public void CheapCostOneForTheOpponent()
    {
        var game = Mastered(cheap: true);

        Assert.Equal(8, Lands(game, P0));
        Assert.Equal(1, Lands(game, P1));
        Assert.True(game.State.Battlefield.Single(x => x.Controller == P1).Tapped);
        Assert.Equal(1, game.State.Player(P0).Hand.Count(x => game.State.Object(x).Card.Name == "Forest"));
    }
}
