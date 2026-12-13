using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and forty-five (override batch 433): Nicanzil, Current Conductor - explore triggers told apart by the card the
/// explore revealed: a land from hand onto the battlefield tapped for a land, a +1/+1 counter on Nicanzil for a nonland card.
/// </summary>
public sealed class EngineRoundFiveHundredFortyFiveTests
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

    static (Game Game, ObjectId Nicanzil) Explored(CardDefinition top)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var card in game.State.InZone(Zone.Hand, P0).ToList())
            game.MoveToZone(card.Id, Zone.Graveyard, card.Owner);
        var nicanzil = Put(game, Cards.Named("Nicanzil, Current Conductor"), 0);
        Settle(game);
        Put(game, top, 0, Zone.Library);
        Put(game, Cards.Named("Merfolk Branchwalker"), 0);
        Settle(game);
        return (game, nicanzil);
    }

    static int Lands(Game game) => game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand);

    [Fact]
    public void ALandExploredPutsALandFromHand()
    {
        var (game, nicanzil) = Explored(Cards.Basic("Forest"));

        var forest = Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.Card.IsLand);
        Assert.True(forest.Tapped);
        Assert.Equal(0, game.State.Object(nicanzil).CountersOf("+1/+1"));
    }

    [Fact]
    public void ANonlandExploredGrowsNicanzil()
    {
        var (game, nicanzil) = Explored(Creature("Elk", "{3}{G}", 3, 3, "Elk"));

        Assert.Equal(1, game.State.Object(nicanzil).CountersOf("+1/+1"));
        Assert.Equal(0, Lands(game));
    }
}
