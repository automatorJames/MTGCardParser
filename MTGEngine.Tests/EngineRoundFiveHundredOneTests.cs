using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and one (override batch 389): Terminal Velocity - put an artifact or creature card from your hand onto the
/// battlefield with haste, sacrificed at your end step, dealing damage equal to its mana value to each creature as it leaves.
/// </summary>
public sealed class EngineRoundFiveHundredOneTests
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

    static (Game Game, ObjectId Ogre, ObjectId Small, ObjectId Big) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0, Zone.Hand);
        var small = Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 1);
        var big = Put(game, Creature("Bear", "{3}{G}", 4, 4, "Bear"), 1);
        Settle(game);
        Cast(game, Put(game, Cards.Named("Terminal Velocity"), 0, Zone.Hand));
        return (game, ogre, small, big);
    }

    [Fact]
    public void ItEntersWithHaste()
    {
        var (game, ogre, small, _) = Setup();

        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);
        Assert.True(Characteristics.Of(game.State, game.State.Object(ogre)).HasKeyword("Haste"));
        Assert.Equal(Zone.Battlefield, game.State.Object(small).Zone);
    }

    [Fact]
    public void AtYourEndStepItGoesAndDealsItsManaValueToEachCreature()
    {
        var (game, ogre, small, big) = Setup();

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(small).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(big).Zone);
    }
}
