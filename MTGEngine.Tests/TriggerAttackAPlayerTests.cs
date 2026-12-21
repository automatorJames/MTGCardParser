using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever you attack a player, target creature that's attacking that player …", "whenever this creature attacks a player who has more life than you" and "… attack the player who has the initiative": the player attacked, the defending player of a two-player game.</summary>
public sealed class TriggerAttackAPlayerTests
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

    static CardDefinition Bear(string name = "Bear") => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [], Power = 2, Toughness = 2 };

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static void Life(Game game, PlayerId player, int life) => game.Emit(new LifeChanged(player, life - game.State.Player(player).Life, "test"));

    static void Attack(Game game, params ObjectId[] creatures)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    [Fact]
    public void The_mentor_gives_an_attacker_first_strike()
    {
        var game = Started();
        Put(game, Cards.Named("Ordruun Mentor"), 0);
        var bear = Put(game, Bear(), 0);

        Attack(game, bear);

        Assert.Contains("FirstStrike", Characteristics.Of(game.State, game.State.Object(bear)).Keywords);
    }

    [Fact]
    public void The_mentor_cant_pick_a_creature_that_isnt_attacking()
    {
        var game = Started();
        Put(game, Cards.Named("Ordruun Mentor"), 0);
        // Put first, so it would be the first candidate offered.
        var idle = Put(game, Bear("Idle Bear"), 0);
        var bear = Put(game, Bear(), 0);

        Attack(game, bear);

        Assert.DoesNotContain("FirstStrike", Characteristics.Of(game.State, game.State.Object(idle)).Keywords);
        Assert.Contains("FirstStrike", Characteristics.Of(game.State, game.State.Object(bear)).Keywords);
    }

    [Theory]
    [InlineData(25, 4)]
    [InlineData(20, 2)]
    public void Namor_pumps_the_others_against_a_player_with_more_life(int theirs, int power)
    {
        var game = Started();
        var namor = Put(game, Cards.Named("Namor, Atlantean King"), 0);
        var bear = Put(game, Bear(), 0);
        Life(game, P1, theirs);

        Attack(game, namor, bear);

        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Fact]
    public void Echoing_assault_copies_an_attacker_as_a_tapped_attacking_one_one()
    {
        var game = Started();
        Put(game, Cards.Named("Echoing Assault"), 0);
        var bear = Put(game, Bear(), 0);

        Attack(game, bear);

        var token = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal("Bear", token.Card.Name);
        Assert.True(token.Tapped);
        Assert.True(token.Attacking);
        Assert.Equal(1, Characteristics.Of(game.State, token).Power);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void The_dispute_pays_a_treasure_for_attacking_the_player_with_the_initiative(bool theyHaveIt, int treasures)
    {
        var game = Started();
        Put(game, Cards.Named("Loot Dispute"), 0);
        Settle(game);
        var before = game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Treasure"));
        if (theyHaveIt)
            game.Emit(new TookInitiative(P1));
        var bear = Put(game, Bear(), 0);

        Attack(game, bear);

        Assert.Equal(before + treasures, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Treasure")));
    }
}
