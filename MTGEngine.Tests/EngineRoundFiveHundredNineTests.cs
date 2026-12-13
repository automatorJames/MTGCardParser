using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and nine (override batch 397): Hedonist's Trove - cast spells from among the cards it exiled, no more than one
/// each turn (and play lands from among them).
/// </summary>
public sealed class EngineRoundFiveHundredNineTests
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

    static (Game Game, ObjectId Golem, ObjectId Drone, ObjectId Forest) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 12; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var golem = Put(game, Creature("Golem", "{2}", 2, 2, "Golem"), 1, Zone.Graveyard);
        var drone = Put(game, Creature("Drone", "{2}", 2, 2, "Drone"), 1, Zone.Graveyard);
        var forest = Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        Settle(game);
        Cast(game, Put(game, Cards.Named("Hedonist's Trove"), 0, Zone.Hand));
        return (game, golem, drone, forest);
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == card);

    [Fact]
    public void OneSpellEachTurnFromAmongThem()
    {
        var (game, golem, drone, forest) = Setup();
        Assert.All(new[] { golem, drone, forest }, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
        Assert.True(Castable(game, golem));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == forest);

        Cast(game, golem);

        Assert.Equal(Zone.Battlefield, game.State.Object(golem).Zone);
        Assert.False(Castable(game, drone));
    }

    [Fact]
    public void AgainNextTurn()
    {
        var (game, golem, drone, _) = Setup();
        Cast(game, golem);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand))
            game.Emit(new Untapped(land.Id));
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.True(Castable(game, drone));
    }
}
