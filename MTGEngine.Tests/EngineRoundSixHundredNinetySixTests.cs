using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-six (override batch 583): Frankenstein's Monster - as it enters, exile X creature cards from your
/// graveyard or it goes to the graveyard instead (Game.PaysEntryPrice, an exile from a graveyard as an entry price, X as cast); it enters
/// with X counters, each +2/+0, +1/+1 or +0/+2.
/// </summary>
public sealed class EngineRoundSixHundredNinetySixTests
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

    static (Game Game, ObjectId Monster, List<ObjectId> Dead) Raise(int x, int dead)
    {
        var game = Started(new EagerAgent(pickNumber: _ => x), new PassiveAgent());
        for (var i = 0; i < x + 2; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var deadOnes = Enumerable.Range(0, dead).Select(i => Put(game, Creature($"Corpse {i}", "{1}{B}", 2, 2, "Zombie"), 0, Zone.Graveyard)).ToList();
        var monster = Put(game, Cards.Named("Frankenstein's Monster"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == monster), P0);
        Settle(game);
        return (game, monster, deadOnes);
    }

    [Fact]
    public void ExilesXAndEntersWithXCounters()
    {
        var (game, monster, dead) = Raise(x: 2, dead: 3);

        Assert.Equal(Zone.Battlefield, game.State.Object(monster).Zone);
        Assert.Equal(2, dead.Count(x => game.State.Object(x).Zone == Zone.Exile));
        var traits = Characteristics.Of(game.State, game.State.Object(monster));
        Assert.Equal(2, game.State.Object(monster).Counters.Values.Sum());
        Assert.True(traits.Power + traits.Toughness >= 5);
    }

    [Fact]
    public void TooFewCorpsesItGoesToTheGraveyard()
    {
        var (game, monster, dead) = Raise(x: 2, dead: 1);

        Assert.Equal(Zone.Graveyard, game.State.Object(monster).Zone);
        Assert.All(dead, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
    }
}
