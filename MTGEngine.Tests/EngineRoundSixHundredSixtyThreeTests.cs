using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-three (override batch 551): Struggle for Sanity - the opponent and you take turns exiling a card from
/// their hand until it is empty; they return the cards they exiled, and the ones you exiled go to their graveyard (FromAmongCards
/// AmongExiledWithThisByThem: the cards linked to the spell that the acting player exiled).
/// </summary>
public sealed class EngineRoundSixHundredSixtyThreeTests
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

    // Targets the other player; picks cards by name in the order it prefers.
    sealed class Prefers(PlayerId me, params string[] order) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets t when t.Candidates.Any(x => x.IsPlayer):
                    return DecisionResponse.Of(t.Candidates.Where(x => x.IsPlayer && x.Player != me).Take(1));
                case ChooseTargets t:
                    var ranked = t.Candidates.OrderBy(x => Array.IndexOf(order, state.Object(x.Object.Value)?.Card.Name) is var i && i >= 0 ? i : 99);
                    return DecisionResponse.Of(ranked.Take(Math.Max(1, t.Min)));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static CardDefinition Named(string name) => new(name, ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []);

    [Fact]
    public void TheyKeepWhatTheyExiledAndLoseWhatYouExiled()
    {
        var game = Started(new Prefers(P0, "B", "C", "A"), new Prefers(P1, "A", "B", "C"));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var spell = Put(game, Cards.Named("Struggle for Sanity"), 0, Zone.Hand);
        foreach (var card in game.State.Player(P1).Hand.ToList())
            game.MoveToZone(card, Zone.Exile, P1);
        var a = Put(game, Named("A"), 1, Zone.Hand);
        var b = Put(game, Named("B"), 1, Zone.Hand);
        var c = Put(game, Named("C"), 1, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(a).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(b).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(c).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(spell).Zone);
    }

    [Fact]
    public void AnEmptyHandLosesNothing()
    {
        var game = Started(new Prefers(P0), new Prefers(P1));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var spell = Put(game, Cards.Named("Struggle for Sanity"), 0, Zone.Hand);
        foreach (var card in game.State.Player(P1).Hand.ToList())
            game.MoveToZone(card, Zone.Exile, P1);
        var elsewhere = game.State.Player(P1).Library.Count;
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        Assert.Empty(game.State.Player(P1).Hand);
        Assert.Empty(game.State.Player(P1).Graveyard);
        Assert.Equal(elsewhere, game.State.Player(P1).Library.Count);
    }
}
