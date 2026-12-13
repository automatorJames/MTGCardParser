using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirty-eight (override batch 426): Natural Balance - a player with six or more lands keeps five and sacrifices
/// the rest; one with four or fewer may search for basic lands up to five.
/// </summary>
public sealed class EngineRoundFiveHundredThirtyEightTests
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

    [Fact]
    public void EachPlayersLandsEvenedToFive()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Forest"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Plains"), 1);
        Settle(game);

        Cast(game, Put(game, Cards.Named("Natural Balance"), 0, Zone.Hand));

        Assert.Equal(5, Lands(game, P1));
        Assert.DoesNotContain(game.State.Player(P1).Hand, x => game.State.Object(x).Card.Name == "Plains");
        Assert.Equal(5, Lands(game, P0));
    }

    [Fact]
    public void FiveLandsUntouched()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Forest"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Plains"), 1);
        Settle(game);
        var library = game.State.Player(P1).Library.Count;

        Cast(game, Put(game, Cards.Named("Natural Balance"), 0, Zone.Hand));

        Assert.Equal(5, Lands(game, P0));
        Assert.Equal(5, Lands(game, P1));
        Assert.Equal(library, game.State.Player(P1).Library.Count);
    }
}
