using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Creatures you control but don't own" (Don Andres, Thieving Amalgam, Edea, Jabs), and "excess damage is dealt to that creature's
/// controller instead" after damage the grammar reads apart from it (Gandalf's Sanction, Ravenous Tyrannosaurus).
/// </summary>
public sealed class FixedNotOwnedTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int owner, int controller, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new PlayerId(owner), new PlayerId(controller), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new PlayerId(controller));
        game.Emit(new SummoningSicknessCleared(new PlayerId(controller)));
        return id;
    }

    static CardDefinition Bear(string name, int power = 2, int toughness = 2) =>
        new(name, ManaCost.Parse("{1}{G}"), [], ["Creature"], ["Bear"], power, toughness, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    [Fact]
    public void DonAndresPumpsOnlyCreaturesYouControlButDontOwn()
    {
        var game = Started();
        Put(game, Cards.Named("Don Andres, the Renegade"), 0, 0);
        var stolen = Put(game, Bear("Stolen"), 1, 0);
        var mine = Put(game, Bear("Mine"), 0, 0);
        var theirs = Put(game, Bear("Theirs"), 1, 1);

        Assert.Equal(4, Power(game, stolen));
        Assert.Equal(2, Power(game, mine));
        Assert.Equal(2, Power(game, theirs));
        Assert.Contains("Pirate", Characteristics.Of(game.State, game.State.Object(stolen)).Subtypes);
    }

    [Fact]
    public void ThievingAmalgamDrainsWhenAStolenCreatureDies()
    {
        var game = Started();
        Put(game, Cards.Named("Thieving Amalgam"), 0, 0);
        var stolen = Put(game, Bear("Stolen"), 1, 0);
        var mine = Put(game, Bear("Mine"), 0, 0);

        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, game.State.Player(P1).Life);

        game.MoveToZone(stolen, Zone.Graveyard);
        Settle(game);
        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.Equal(22, game.State.Player(P0).Life);
    }

    [Fact]
    public void GandalfsSanctionSendsTheExcessToTheController()
    {
        var game = Started();
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Named("Shock"), 0, 0, Zone.Graveyard);
        Put(game, Cards.Basic("Island"), 0, 0);
        Put(game, Cards.Basic("Mountain"), 0, 0);
        Put(game, Cards.Basic("Island"), 0, 0);
        var bear = Put(game, Bear("Target", 2, 2), 1, 1);
        var spell = Put(game, Cards.Named("Gandalf's Sanction"), 0, 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == spell), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear)?.Zone ?? Zone.Graveyard);
        Assert.Equal(17, game.State.Player(P1).Life);
    }
}
