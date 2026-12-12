using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and seventy-one (override batch 260): The Soul Stone and The Mind Stone - harnessing records the
/// Harnessed designation on the permanent, and each Stone's ∞ ability triggers only while it's harnessed.
/// </summary>
public sealed class EngineRoundThreeHundredSeventyOneTests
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

    static void Harness(Game game, ObjectId stone)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == stone), P0);
        Settle(game);
    }

    [Fact]
    public void TheMindStoneBlinksOnceHarnessed()
    {
        var game = Started();
        var stone = Put(game, Cards.Named("The Mind Stone"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        game.Emit(new ManaAdded(P0, Color.White, 6));

        Harness(game, stone);
        Assert.True(Filters.Designated(game.State, game.State.Object(stone), "Harnessed"));
        var moves = game.State.Object(bear).ZoneChangeCount;
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(moves + 2, game.State.Object(bear).ZoneChangeCount);
    }

    [Fact]
    public void AnUnharnessedMindStoneDoesNothing()
    {
        var game = Started();
        Put(game, Cards.Named("The Mind Stone"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var moves = game.State.Object(bear).ZoneChangeCount;

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(moves, game.State.Object(bear).ZoneChangeCount);
    }

    [Fact]
    public void TheSoulStoneReturnsACreatureOnceHarnessed()
    {
        var game = Started();
        var stone = Put(game, Cards.Named("The Soul Stone"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 0);
        var dead = Put(game, Creature("Old Ghost", "{2}{B}", 3, 3), 0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Black, 7));

        Harness(game, stone);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(dead).Zone);
    }

    [Fact]
    public void AnUnharnessedSoulStoneReturnsNothing()
    {
        var game = Started();
        Put(game, Cards.Named("The Soul Stone"), 0);
        var dead = Put(game, Creature("Old Ghost", "{2}{B}", 3, 3), 0, Zone.Graveyard);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(dead).Zone);
    }
}
