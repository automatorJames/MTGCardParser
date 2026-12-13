using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy: a lasting "you may play that card" (Lasting around Optional PlayCard) is a permission held for its
/// duration, not a yes or no asked as the effect resolves - a no there lost it (Mind's Desire and 94 other cards).
/// </summary>
public sealed class EngineRoundSixHundredSeventyTests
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

    // Answers no to every yes or no; otherwise passes.
    sealed class SaysNo : IDecisionMaker
    {
        public int Asked { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo:
                    Asked++;
                    return new DecisionResponse(Yes: false);
                case ChooseTargets t:
                    return DecisionResponse.Of(t.Candidates.Take(t.Min));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    [Fact]
    public void MindsDesireLeavesThePermissionEvenIfAskedNothing()
    {
        var you = new SaysNo();
        var game = Started(you, new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Island"), 0);
        var desire = Put(game, Cards.Named("Mind's Desire"), 0, Zone.Hand);
        foreach (var seeded in game.State.Player(P0).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P0);
        var card = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == desire), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(card).Zone);
        Assert.Equal(0, you.Asked);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
    }

    [Fact]
    public void ThePermissionEndsWithTheTurn()
    {
        var game = Started(new SaysNo(), new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Island"), 0);
        var desire = Put(game, Cards.Named("Mind's Desire"), 0, Zone.Hand);
        foreach (var seeded in game.State.Player(P0).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P0);
        var card = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == desire), P0);
        Settle(game);

        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
    }
}
