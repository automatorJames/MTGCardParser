using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seven (override batch 594): Alania, Divergent Storm - the first instant, the first sorcery and the first
/// other otter spell you cast each turn: you may have target opponent draw a card, and if you do, the spell is copied.
/// </summary>
public sealed class EngineRoundSevenHundredSevenTests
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

    static (Game Game, List<ObjectId> Divinations) Storm(bool draw)
    {
        var game = Started(new EagerAgent(yesNo: _ => draw), new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Named("Alania, Divergent Storm"), 0);
        var divinations = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Divination"), 0, Zone.Hand)).ToList();
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, divinations);
    }

    [Fact]
    public void TheFirstSorceryIsCopiedTheSecondIsNot()
    {
        var (game, divinations) = Storm(draw: true);
        var theirs = game.State.Player(P1).Hand.Count;

        Cast(game, divinations[0]);
        Assert.Equal(theirs + 1, game.State.Player(P1).Hand.Count);
        Assert.Equal(1 + 4, game.State.Player(P0).Hand.Count);

        Cast(game, divinations[1]);
        Assert.Equal(theirs + 1, game.State.Player(P1).Hand.Count);
        Assert.Equal(5 - 1 + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void NoDrawForTheOpponentNoCopy()
    {
        var (game, divinations) = Storm(draw: false);
        var theirs = game.State.Player(P1).Hand.Count;

        Cast(game, divinations[0]);

        Assert.Equal(theirs, game.State.Player(P1).Hand.Count);
        Assert.Equal(1 + 2, game.State.Player(P0).Hand.Count);
    }
}
