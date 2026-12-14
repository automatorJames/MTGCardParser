using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-seven (override batch 633): Panglacial Wurm - while you're searching your library, you may cast it
/// from your library (CastWhileSearchingLibrary, read by SearchLibrary through Game.CastWhileSearching).
/// </summary>
public sealed class EngineRoundSevenHundredFortySevenTests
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

    static (Game Game, ObjectId Wurm) Search(int forests, bool cast = true)
    {
        var game = Started(new EagerAgent(yesNo: _ => cast), new PassiveAgent());
        var wurm = Put(game, Cards.Named("Panglacial Wurm"), 0, Zone.Library);
        var growth = Put(game, Cards.Named("Rampant Growth"), 0, Zone.Hand);
        for (var i = 0; i < forests; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == growth), P0);
        Settle(game);
        return (game, wurm);
    }

    [Fact]
    public void ItIsCastWhileTheLibraryIsSearched()
    {
        var (game, wurm) = Search(9);

        Assert.Equal(Zone.Battlefield, game.State.Object(wurm).Zone);
        Assert.True(game.State.Battlefield.Where(x => x.Card.Name == "Forest").All(x => x.Tapped));
    }

    [Fact]
    public void NotWithoutTheMana()
    {
        var (game, wurm) = Search(8);

        Assert.Equal(Zone.Library, game.State.Object(wurm).Zone);
    }

    [Fact]
    public void ItMayStayThere()
    {
        var (game, wurm) = Search(9, cast: false);

        Assert.Equal(Zone.Library, game.State.Object(wurm).Zone);
    }
}
