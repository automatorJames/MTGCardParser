using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirty-six (override batch 424): Tibalt's Trickery - counter target spell; its controller mills 1-3 at random,
/// exiles until a nonland card with another name, may cast it free, and puts the exiled cards on the bottom.
/// </summary>
public sealed class EngineRoundFiveHundredThirtySixTests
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

    sealed class AtTheOgre : IDecisionMaker
    {
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.FirstOrDefault(x => x.IsObject && state.Object(x.Object.Value) is { Zone: Zone.Stack } spell && spell.Card.Name == "Ogre") is { } ogre
                ? DecisionResponse.Of([ogre])
                : eager.Decide(state, decision);
    }

    [Fact]
    public void CounteredAndAnotherNamedSpellCastFree()
    {
        var game = Started(new AtTheOgre(), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var twin = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0, Zone.Library);
        var forests = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Library)).ToList();
        Settle(game);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == ogre), P0);
        var trickery = Put(game, Cards.Named("Tibalt's Trickery"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == trickery), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.InRange(forests.Count(x => game.State.Object(x).Zone == Zone.Graveyard), 1, 3);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Library, game.State.Object(twin).Zone);
        Assert.Contains(twin, game.State.Player(P0).Library.TakeLast(3));
        Assert.All(forests, x => Assert.NotEqual(Zone.Exile, game.State.Object(x).Zone));
    }
}
