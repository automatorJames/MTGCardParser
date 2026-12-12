using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-seven (override batch 366): Glimpse the Cosmos - as long as you control a giant, it can be cast
/// from your graveyard for {U}, and cast that way it's exiled rather than put back (the card's own permission carrying its rider).
/// </summary>
public sealed class EngineRoundFourHundredSeventySevenTests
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

    static (Game Game, ObjectId Glimpse) Setup(Zone glimpseIn, bool giant)
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Plains"), 0, Zone.Library);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        if (giant)
            Put(game, Creature("Hill Giant", "{3}{R}", 3, 3, "Giant"), 0);
        var glimpse = Put(game, Cards.Named("Glimpse the Cosmos"), 0, glimpseIn);
        Settle(game);
        return (game, glimpse);
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == card);

    [Fact]
    public void FromTheGraveyardWithAGiantThenExiled()
    {
        var (game, glimpse) = Setup(Zone.Graveyard, giant: true);
        var hand = game.State.Player(P0).Hand.Count;

        Cast(game, glimpse);

        Assert.Equal(Zone.Exile, game.State.Object(glimpse).Zone);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        // Paid {U}, not {1}{U}: one Island still untapped.
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Island" && !x.Tapped);
    }

    [Fact]
    public void NotWithoutAGiant()
    {
        var (game, glimpse) = Setup(Zone.Graveyard, giant: false);

        Assert.False(Castable(game, glimpse));
    }

    [Fact]
    public void CastFromHandItGoesToTheGraveyard()
    {
        var (game, glimpse) = Setup(Zone.Hand, giant: true);

        Cast(game, glimpse);

        Assert.Equal(Zone.Graveyard, game.State.Object(glimpse).Zone);
    }
}
