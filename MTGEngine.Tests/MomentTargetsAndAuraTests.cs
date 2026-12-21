using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Each of any number of target creatures that entered this turn" (Sweet-Gum Recluse): only those that entered may be chosen.
/// "Enchanted opponent creates a clue token, a food token, and a junk token" and "at the beginning of combat on enchanted
/// opponent's turn" (Overencumbered): the player the aura is on.
/// </summary>
public sealed class MomentTargetsAndAuraTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: false),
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

    static CardDefinition Creature(string name, int power) =>
        new(name, ManaCost.Parse("{1}"), [], ["Creature"], [], power, power, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static int Tokens(Game game, PlayerId player, string name) =>
        game.State.Objects.Values.Count(x => x.Zone == Zone.Battlefield && x.Controller == player && x.Card.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Sweet_gum_recluse_counters_only_creatures_that_entered_this_turn()
    {
        var game = Started();
        var old = Put(game, Creature("Bear", 2), 0);
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var fresh = Put(game, Creature("Elk", 2), 0);
        Put(game, Cards.Named("Sweet-Gum Recluse"), 0);
        Settle(game);

        Assert.Equal(3, game.State.Object(fresh).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(old).CountersOf("+1/+1"));
    }

    [Fact]
    public void Overencumbered_gives_the_enchanted_opponent_the_tokens_and_taxes_their_attack()
    {
        var game = Started();
        var aura = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(aura, Cards.Named("Overencumbered"), P0, P0, Zone.Hand)));
        game.MoveToZone(aura, Zone.Battlefield, P0, attachToPlayer: P1);
        Settle(game);

        Assert.Equal(1, Tokens(game, P1, "Clue"));
        Assert.Equal(1, Tokens(game, P1, "Food"));
        Assert.Equal(1, Tokens(game, P1, "Junk"));
        Assert.Equal(0, Tokens(game, P0, "Clue"));

        // Not on your own turn; on theirs they decline to pay, and their creatures can't attack.
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        var bear = Put(game, Creature("Bear", 2), 1);
        game.Emit(new TurnBegan(3, P1));
        game.Emit(new StepBegan(Step.BeginCombat, P1));
        Settle(game);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).Cant("Attack"));
    }
}
