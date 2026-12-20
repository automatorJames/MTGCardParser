using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever you or a permanent you control becomes the target of a spell or ability an opponent controls": a player or a permanent of theirs.</summary>
public sealed class WheneverYouOrAPermanentIsTargetedTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Targets what it's told to; says no to paying anything.</summary>
    sealed class Agent(Func<TargetRef, bool> aim = null, bool pays = false) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => aim?.Invoke(x) ?? true).Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: pays),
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

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>P1 casts a Shock at whatever <paramref name="aim"/> picks.</summary>
    static Game Shocked(string watcher, Func<TargetRef, bool> aim, out ObjectId mine)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), new Agent(pays: true), new Agent(aim), 0);
        Put(game, Cards.Named(watcher), 0);
        mine = Put(game, Cards.Basic("Island") with { Name = "My Bear", Types = ["Creature"], Subtypes = [], Power = 2, Toughness = 2 }, 0);
        Put(game, Cards.Basic("Mountain"), 1);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        return game;
    }

    [Fact]
    public void Leovold_draws_when_you_are_targeted()
    {
        var game = Shocked("Leovold, Emissary of Trest", x => x.IsPlayer && x.Player == P0, out _);
        var hand = game.P0().Hand.Count;

        Settle(game);

        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(18, game.P0().Life);
    }

    [Fact]
    public void Leovold_draws_when_a_permanent_of_yours_is_targeted()
    {
        ObjectId bear = default;
        var game = Shocked("Leovold, Emissary of Trest", x => x.IsObject && x.Object == bear, out bear);
        var hand = game.P0().Hand.Count;

        Settle(game);

        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void Leovold_doesnt_draw_when_the_opponent_targets_themselves()
    {
        var game = Shocked("Leovold, Emissary of Trest", x => x.IsPlayer && x.Player == P1, out _);
        var hand = game.P0().Hand.Count;

        Settle(game);

        Assert.Equal(hand, game.P0().Hand.Count);
    }

    [Fact]
    public void The_mariner_counters_a_spell_aimed_at_you_unless_its_controller_pays()
    {
        var game = Shocked("Unsettled Mariner", x => x.IsPlayer && x.Player == P0, out _);

        Settle(game);

        Assert.Equal(20, game.P0().Life);
    }
}
