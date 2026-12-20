using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Triggers on who is attacked: "whenever enchanted player is attacked" and "whenever a player attacks enchanted player with one or
/// more creatures" (the curses), "whenever a creature attacks enchanted player", and "whenever you attack a player" with "that
/// player" the one attacked.
/// </summary>
public sealed class WheneverAttackedTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [], Power = 2, Toughness = 2 };

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(), 0);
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

    /// <summary>A curse of <paramref name="owner"/>'s on <paramref name="cursed"/>.</summary>
    static ObjectId Curse(Game game, string name, int owner, PlayerId cursed)
    {
        var curse = Put(game, Cards.Named(name), owner);
        game.Emit(new Attached(curse, null, cursed));
        return curse;
    }

    /// <summary><paramref name="attacker"/>'s creatures attack the other player, on <paramref name="attacker"/>'s turn.</summary>
    static void Attack(Game game, PlayerId attacker, params ObjectId[] creatures)
    {
        var defender = attacker == P0 ? P1 : P0;
        game.Emit(new TurnBegan(game.State.Turn + 1, attacker));
        game.Emit(new StepBegan(Step.DeclareAttackers, attacker));
        game.Emit(new AttackersDeclared(attacker, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(defender))));
        Settle(game);
    }

    [Fact]
    public void Attacking_the_cursed_opponent_gains_you_life_and_them_nothing()
    {
        var game = Started();
        Curse(game, "Curse of Vitality", 0, P1);
        var bear = Put(game, Bear(), 0);
        var (mine, theirs) = (game.P0().Life, game.P1().Life);

        Attack(game, P0, bear);

        Assert.Equal(mine + 2, game.P0().Life);
        Assert.Equal(theirs, game.P1().Life);
    }

    [Fact]
    public void A_curse_on_yourself_rewards_the_opponent_attacking_you_too()
    {
        var game = Started();
        Curse(game, "Curse of Vitality", 0, P0);
        var bear = Put(game, Bear(), 1);
        var (mine, theirs) = (game.P0().Life, game.P1().Life);

        Attack(game, P1, bear);

        Assert.Equal(mine + 2, game.P0().Life);
        Assert.Equal(theirs + 2, game.P1().Life);
    }

    [Fact]
    public void Attacking_the_uncursed_player_does_nothing()
    {
        var game = Started();
        Curse(game, "Curse of Vitality", 0, P1);
        var bear = Put(game, Bear(), 1);
        var (mine, theirs) = (game.P0().Life, game.P1().Life);

        Attack(game, P1, bear);

        Assert.Equal(mine, game.P0().Life);
        Assert.Equal(theirs, game.P1().Life);
    }

    [Fact]
    public void Curse_of_disturbance_makes_a_zombie_for_the_attacker()
    {
        var game = Started();
        Curse(game, "Curse of Disturbance", 0, P1);
        var bear = Put(game, Bear(), 0);

        Attack(game, P0, bear);

        Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Zombie"));
        Assert.DoesNotContain(game.BattlefieldOf(1), x => x.Card.Subtypes.Contains("Zombie"));
    }

    [Fact]
    public void A_creature_attacking_the_cursed_player_gets_a_counter()
    {
        var game = Started();
        Curse(game, "Curse of Predation", 0, P1);
        var bear = Put(game, Bear(), 0);

        Attack(game, P0, bear);

        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void A_creature_attacking_the_other_player_gets_no_counter()
    {
        var game = Started();
        Curse(game, "Curse of Predation", 0, P1);
        var bear = Put(game, Bear(), 1);

        Attack(game, P1, bear);

        Assert.Equal(0, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void Each_creature_attacking_the_forsaken_gains_its_controller_life()
    {
        var game = Started();
        Curse(game, "Curse of the Forsaken", 1, P1);
        var first = Put(game, Bear(), 0);
        var second = Put(game, Bear("Other Bear"), 0);
        var life = game.P0().Life;

        Attack(game, P0, first, second);

        Assert.Equal(life + 2, game.P0().Life);
    }

    [Fact]
    public void The_attacking_player_may_make_a_zombie()
    {
        var game = Started();
        Curse(game, "Curse of Shallow Graves", 1, P1);
        var bear = Put(game, Bear(), 0);

        Attack(game, P0, bear);

        var zombie = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Zombie"));
        Assert.True(zombie.Tapped);
    }

    [Fact]
    public void The_attacking_player_may_rummage()
    {
        var game = Started();
        Curse(game, "Curse of Chaos", 1, P1);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0);
        var hand = game.P0().Hand.Count;
        var graveyard = game.P0().Graveyard.Count;

        Attack(game, P0, bear);

        Assert.Equal(graveyard + 1, game.P0().Graveyard.Count);
        Assert.Equal(hand, game.P0().Hand.Count);
    }

    sealed class CountingAgent : IDecisionMaker
    {
        public int TargetsAsked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets)
                TargetsAsked++;
            return new EagerAgent().Decide(state, decision);
        }
    }

    [Fact]
    public void The_attacking_player_picks_what_to_tap_or_untap()
    {
        var curser = new CountingAgent();
        var attacker = new CountingAgent();
        var game = Started(attacker, curser);
        Curse(game, "Curse of Inertia", 1, P1);
        var bear = Put(game, Bear(), 0);
        var land = Put(game, Cards.Basic("Plains"), 1);

        Attack(game, P0, bear);

        Assert.Equal(0, curser.TargetsAsked);
        Assert.Equal(1, attacker.TargetsAsked);
        Assert.Empty(game.State.Stack);
    }

    [Fact]
    public void Attacking_a_player_creates_a_lander()
    {
        var game = Started();
        var explorer = Put(game, Cards.Named("Horizon Explorer"), 0);

        Attack(game, P0, explorer);

        Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Lander"));
    }

    [Fact]
    public void Karazikar_taps_and_goads_a_creature_of_the_player_attacked()
    {
        var game = Started();
        var tyrant = Put(game, Cards.Named("Karazikar, the Eye Tyrant"), 0);
        var mine = Put(game, Bear("My Bear"), 0);
        var theirs = Put(game, Bear("Their Bear"), 1);

        Attack(game, P0, mine);

        Assert.True(game.State.Object(theirs).Tapped);
        Assert.False(game.State.Object(tyrant).Tapped);
    }
}
