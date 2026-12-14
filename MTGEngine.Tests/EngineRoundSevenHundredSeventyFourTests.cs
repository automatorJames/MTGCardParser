using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-four: 400.7 for a trigger about an object that has moved again before it resolves.
/// "When this aura is put into a graveyard from the battlefield, return it to its owner's hand" finds the card in the graveyard;
/// exiled from there in response, it's a new object, and stays exiled (Rancor came back from exile). Moves the resolving ability
/// makes itself ("exile it, then return it") are its own and still count.
/// </summary>
public sealed class EngineRoundSevenHundredSeventyFourTests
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

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static (Game Game, ObjectId Rancor) RancorDying()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var bear = Bear(game, 0);
        var rancor = Put(game, Cards.Named("Rancor"), 0);
        game.Emit(new Attached(rancor, bear));
        Settle(game);
        game.MoveToZone(bear, Zone.Graveyard, P0);
        game.CheckStateAndTriggers();
        game.CheckStateAndTriggers();
        return (game, rancor);
    }

    [Fact]
    public void RancorReturnsToHand()
    {
        var (game, rancor) = RancorDying();
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(rancor).Zone);
    }

    [Fact]
    public void RancorExiledInResponseStaysExiled()
    {
        var (game, rancor) = RancorDying();
        Assert.Equal(Zone.Graveyard, game.State.Object(rancor).Zone);
        Assert.NotEmpty(game.State.Stack);
        game.MoveToZone(rancor, Zone.Exile, P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(rancor).Zone);
    }

    [Fact]
    public void PersistReturnsAKitchenFinks()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);

        game.MoveToZone(finks, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(finks).Zone);
    }

    [Fact]
    public void PersistDoesntReturnAKitchenFinksExiledInResponse()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var finks = Put(game, Cards.Named("Kitchen Finks"), 0);
        Settle(game);
        game.MoveToZone(finks, Zone.Graveyard, P0);
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);

        game.MoveToZone(finks, Zone.Exile, P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(finks).Zone);
    }
}
