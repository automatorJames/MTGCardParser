using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and forty-eight (override batch 436): Dimensional Breach - every permanent exiled, then at each player's upkeep
/// for the rest of the game that player returns one of the cards they own exiled with it.
/// </summary>
public sealed class EngineRoundFiveHundredFortyEightTests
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
    public void AllExiledThenOneBackEachUpkeep()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var mine = new[] { Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0), Put(game, Cards.Basic("Forest"), 0) };
        var theirs = new[] { Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1), Put(game, Cards.Basic("Mountain"), 1) };
        Settle(game);
        var breach = Put(game, Cards.Named("Dimensional Breach"), 0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(breach, P0, game.State.Object(breach).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == breach), P0);
        Settle(game);

        Assert.All(mine.Concat(theirs), x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Single(theirs, x => game.State.Object(x).Zone == Zone.Battlefield);
        Assert.All(mine, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Single(mine, x => game.State.Object(x).Zone == Zone.Battlefield);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.All(theirs, x => Assert.Equal(Zone.Battlefield, game.State.Object(x).Zone));
        Assert.All(theirs, x => Assert.Equal(P1, game.State.Object(x).Controller));
    }
}
