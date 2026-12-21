using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// End-step triggers that ask what happened this turn: "if no creatures died this turn" (Titan Hunter), "if no permanents left the
/// battlefield this turn" (Sarevok), "if you cycled two or more cards this turn" (Spellpyre Phoenix) and "if a creature card left your
/// graveyard this turn" (Syrix).
/// </summary>
public sealed class TimingEndStepHistoryTests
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

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, int power, params string[] subtypes) =>
        new(name, ManaCost.Parse("{1}"), [], ["Creature"], [.. subtypes], power, power, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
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

    static void EndStep(Game game, PlayerId whose)
    {
        game.Emit(new StepBegan(Step.End, whose));
        Settle(game);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 20)]
    public void Titan_hunter_hits_the_player_only_if_nothing_died(bool died, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Titan Hunter"), 0);
        var bear = Put(game, Creature("Bear", 2), 1);
        if (died)
            game.MoveToZone(bear, Zone.Graveyard, P1);
        EndStep(game, P0);

        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(false, 17)]
    [InlineData(true, 20)]
    public void Sarevok_needs_no_permanent_to_have_left(bool left, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Sarevok, Deathbringer"), 0);
        var land = Put(game, Cards.Basic("Plains"), 1);
        game.Emit(new TurnBegan(3, P1));
        if (left)
            game.MoveToZone(land, Zone.Hand, P1);
        EndStep(game, P1);

        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(1, Zone.Graveyard)]
    [InlineData(2, Zone.Hand)]
    public void Spellpyre_phoenix_returns_after_two_cyclings(int cycled, Zone zone)
    {
        var game = Started();
        var phoenix = Put(game, Cards.Named("Spellpyre Phoenix"), 0, Zone.Graveyard);
        for (var i = 0; i < cycled; i++)
        {
            var wraith = Put(game, Cards.Named("Street Wraith"), 0, Zone.Hand);
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wraith), P0);
            Settle(game);
        }
        EndStep(game, P0);

        Assert.Equal(zone, game.State.Object(phoenix).Zone);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Syrix_needs_a_creature_card_to_have_left_your_graveyard(bool creature, bool fired)
    {
        var game = Started();
        Put(game, Cards.Named("Syrix, Carrier of the Flame"), 0);
        Put(game, Creature("Firebird", 3, "Phoenix"), 0);
        var card = Put(game, creature ? Creature("Bear", 2) : Cards.Basic("Swamp"), 0, Zone.Graveyard);
        game.MoveToZone(card, Zone.Hand, P0);
        EndStep(game, P0);

        Assert.Equal(fired, game.State.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Amount == 3));
    }
}
