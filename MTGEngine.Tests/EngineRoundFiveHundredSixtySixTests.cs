using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and sixty-six (override batch 454): Vivien, Champion of the Wilds' −2 - one of the top three exiled face
/// down, the rest to the bottom; a creature card exiled this way may be cast while it remains exiled.
/// </summary>
public sealed class EngineRoundFiveHundredSixtySixTests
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

    static (Game Game, ObjectId Exiled, List<ObjectId> Others) Minus(Func<int, CardDefinition> card)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var vivien = Put(game, Cards.Named("Vivien, Champion of the Wilds"), 0);
        var cards = Enumerable.Range(0, 3).Select(i => Put(game, card(i), 0, Zone.Library)).ToList();
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == vivien), P0);
        Settle(game);
        var exiled = Assert.Single(cards, x => game.State.Object(x).Zone == Zone.Exile);
        return (game, exiled, cards.Where(x => x != exiled).ToList());
    }

    [Fact]
    public void TheExiledCreatureCanBeCast()
    {
        var (game, exiled, rest) = Minus(i => Creature($"Bear {i}", "{1}{G}", 2, 2, "Bear"));

        var library = game.State.Player(P0).Library;
        Assert.All(rest, x => Assert.Contains(x, library.TakeLast(2)));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == exiled), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(exiled).Zone);
    }

    [Fact]
    public void ANoncreatureStaysExiled()
    {
        var (game, exiled, _) = Minus(_ => Cards.Named("Lightning Bolt"));

        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == exiled);
    }
}
