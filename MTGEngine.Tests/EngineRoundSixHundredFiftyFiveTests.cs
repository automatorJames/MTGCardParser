using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-five (override batch 543): Lim-Dûl's Vault - as many times as you choose, pay 1 life to put the five
/// cards looked at on the bottom and look at the next five; then shuffle and put the last five looked at on top.
/// </summary>
public sealed class EngineRoundSixHundredFiftyFiveTests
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

    // Says yes the first `times` times it's asked.
    sealed class Payer(int times) : IDecisionMaker
    {
        int asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Take(t.Min > 0 ? t.Min : t.Max)),
                YesNo => new DecisionResponse(Yes: asked++ < times),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheLastFiveLookedAtEndOnTop(int pays)
    {
        var game = Started(new Payer(pays), new PassiveAgent());
        foreach (var seeded in game.State.Player(P0).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P0);
        var cards = new List<ObjectId>();
        for (var i = 14; i >= 0; i--)
            cards.Insert(0, Put(game, Creature($"Card {i}", "{G}", 1, 1), 0, Zone.Library));
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        var vault = Put(game, Cards.Named("Lim-Dûl's Vault"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(cards, game.State.Player(P0).Library.ToList());
        var life = game.State.Player(P0).Life;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == vault), P0);
        Settle(game);

        Assert.Equal(life - pays, game.State.Player(P0).Life);
        Assert.Equal(15, game.State.Player(P0).Library.Count);
        Assert.Equal(cards.Skip(5 * pays).Take(5).ToHashSet(), game.State.Player(P0).Library.Take(5).ToHashSet());
    }
}
