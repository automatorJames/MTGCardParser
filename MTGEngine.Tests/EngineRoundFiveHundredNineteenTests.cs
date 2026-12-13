using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and nineteen (override batch 407): Invasion of Alara - exile until two nonland cards of mana value 4 or less,
/// cast one free, put the other into your hand, the rest to the bottom.
/// </summary>
public sealed class EngineRoundFiveHundredNineteenTests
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
    public void CastOneHandTheOtherBottomTheRest()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" })
            Put(game, Cards.Basic(land), 0);
        // The library, from the bottom of what's put: the ox stays on top of the rest.
        var ox = Put(game, Creature("Ox", "{1}{W}", 2, 4, "Ox"), 0, Zone.Library);
        var elk = Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 0, Zone.Library);
        var mountain = Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        Settle(game);

        Cast(game, Put(game, Cards.Named("Invasion of Alara // Awaken the Maelstrom"), 0, Zone.Hand));
        Settle(game);

        var cast = new[] { bear, elk }.Count(x => game.State.Object(x).Zone == Zone.Battlefield);
        var held = new[] { bear, elk }.Count(x => game.State.Object(x).Zone == Zone.Hand);
        Assert.Equal(1, cast);
        Assert.Equal(1, held);
        var library = game.State.Player(P0).Library;
        Assert.Equal(ox, library[0]);
        Assert.True(new[] { forest, dragon, mountain }.ToHashSet().SetEquals(library.TakeLast(3)));
    }
}
