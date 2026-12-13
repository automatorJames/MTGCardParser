using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-two (override batch 540): Warp World - each player shuffles the permanents they own into their library,
/// reveals that many, puts the artifacts, creatures and lands (then the enchantments) onto the battlefield, and the rest on the bottom.
/// </summary>
public sealed class EngineRoundSixHundredFiftyTwoTests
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
    public void PermanentsAreShuffledAndRevealedBack()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        for (var i = 0; i < 10; i++)
            Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        var warp = Put(game, Cards.Named("Warp World"), 0, Zone.Hand);
        foreach (var seeded in game.State.Player(P1).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P1);
        var islands = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Island"), 1)).ToList();
        for (var i = 0; i < 10; i++)
            Put(game, Cards.Named("Divination"), 1, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var library0 = game.State.Player(P0).Library.Count;
        var library1 = game.State.Player(P1).Library.Count;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == warp), P0);
        Settle(game);

        // All of yours are permanents: as many come back, untapped.
        var yours = game.State.Battlefield.Where(x => x.Controller == P0).ToList();
        Assert.Equal(9, yours.Count);
        Assert.All(yours, x => Assert.False(x.Tapped));
        Assert.Equal(library0, game.State.Player(P0).Library.Count);
        Assert.Equal(Zone.Graveyard, game.State.Object(warp).Zone);
        // Theirs: the lands among the two revealed return; the Divinations revealed go to the bottom.
        var theirs = game.State.Battlefield.Where(x => x.Controller == P1).ToList();
        Assert.All(theirs, x => Assert.True(x.Card.IsLand));
        Assert.True(theirs.Count < 2);
        Assert.Equal(library1 + 2 - theirs.Count, game.State.Player(P1).Library.Count);
        var bottom = game.State.Player(P1).Library.TakeLast(2 - theirs.Count).Select(x => game.State.Object(x).Card);
        Assert.All(bottom, x => Assert.Equal("Divination", x.Name));
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => islands.Contains(x.Object) && x.To == Zone.Library);
    }
}
