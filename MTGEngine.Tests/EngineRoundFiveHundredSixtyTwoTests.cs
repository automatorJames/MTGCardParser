using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and sixty-two (override batch 450): Memories Returning - of the top five, you and the opponent alternate: yours
/// to your hand, theirs to the bottom of your library, the last to your hand.
/// </summary>
public sealed class EngineRoundFiveHundredSixtyTwoTests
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
    public void ThreeToHandTwoToTheBottom()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var sixth = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var revealed = Enumerable.Range(0, 5).Select(i => Put(game, Creature($"Memory {i}", "{1}", 1, 1, "Spirit"), 0, Zone.Library)).ToList();
        var spell = Put(game, Cards.Named("Memories Returning"), 0, Zone.Exile);
        Settle(game);
        game.Emit(new PermissionGranted(new PlayPermission(spell, P0, game.State.Object(spell).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell), P0);
        Settle(game);

        var hand = game.State.Player(P0).Hand;
        Assert.Equal(3, revealed.Count(hand.Contains));
        var library = game.State.Player(P0).Library;
        Assert.Equal(sixth, library[0]);
        Assert.All(library.TakeLast(2), x => Assert.Contains(x, revealed));
        Assert.Equal(2, revealed.Count(library.Contains));
    }
}
