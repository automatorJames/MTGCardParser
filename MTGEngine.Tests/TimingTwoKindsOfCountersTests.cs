using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "When you do, put two +1/+1 counters and a flying counter on target attacking creature" (Guide of Souls): both kinds on the one
/// target. And Donald Blake's power-up, "put two +1/+1 counters and a flying counter on donald blake. he becomes a god warrior
/// hero": the new types are what the ability does, not a static of the card.
/// </summary>
public sealed class TimingTwoKindsOfCountersTests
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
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

    [Theory]
    [InlineData(3, 2, 1)]
    [InlineData(2, 0, 0)]
    public void Guide_of_souls_puts_both_kinds_on_the_attacker(int energy, int plusOnes, int flying)
    {
        var game = Started();
        var bear = Put(game, new CardDefinition("Bear", ManaCost.Parse("{1}"), [], ["Creature"], [], 2, 2, null, [], [], []), 0);
        Put(game, Cards.Named("Guide of Souls"), 0);
        game.Emit(new EnergyChanged(P0, energy));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bear], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bear, TargetRef.Of(P1))));
        Settle(game);

        var attacker = game.State.Object(bear);
        Assert.Equal(plusOnes, attacker.CountersOf("+1/+1"));
        Assert.Equal(flying, attacker.CountersOf("flying"));
        Assert.Equal(flying == 1, Characteristics.Of(game.State, attacker).Subtypes.Contains("Angel"));
    }

    [Fact]
    public void Donald_blake_becomes_a_god_only_when_powered_up()
    {
        var game = Started();
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var donald = Put(game, Cards.Named("Donald Blake, Guise of Thor"), 0);
        Settle(game);
        Assert.DoesNotContain("God", Characteristics.Of(game.State, game.State.Object(donald)).Subtypes);

        var powerUp = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == donald && x.Text.Contains("power-up", StringComparison.OrdinalIgnoreCase));
        game.Take(powerUp, P0);
        Settle(game);

        var powered = game.State.Object(donald);
        Assert.Equal(2, powered.CountersOf("+1/+1"));
        Assert.Equal(1, powered.CountersOf("flying"));
        Assert.Contains("God", Characteristics.Of(game.State, powered).Subtypes);
    }
}
