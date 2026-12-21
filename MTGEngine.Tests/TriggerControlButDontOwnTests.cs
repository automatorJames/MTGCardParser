using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"A creature you control but don't own", "… you own but don't control": controlled (or owned) by you, and its owner isn't its controller.</summary>
public sealed class TriggerControlButDontOwnTests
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

    /// <summary>The opponent's creature, under your control.</summary>
    static ObjectId Stolen(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P1, P1, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    [Fact]
    public void The_amalgam_drains_the_owner_of_a_stolen_creature_that_dies()
    {
        var game = Started();
        Put(game, Cards.Named("Thieving Amalgam"), 0);
        var stolen = Stolen(game, Bear("Their Bear"));
        var mine = Put(game, Bear(), 0);
        Settle(game);
        Assert.Equal(P0, game.State.Object(stolen).Controller);

        game.Destroy(mine);
        Settle(game);
        Assert.Equal(20, game.State.Player(P1).Life);

        game.Destroy(stolen);
        Settle(game);
        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.Equal(22, game.State.Player(P0).Life);
    }

    [Fact]
    public void Edea_returns_a_stolen_creature_to_its_owner_and_draws()
    {
        var game = Started();
        Put(game, Cards.Named("Edea, Possessed Sorceress"), 0);
        var stolen = Stolen(game, Bear("Their Bear"));
        Settle(game);
        var hand = game.P0().Hand.Count;

        game.Destroy(stolen);
        Settle(game);

        var back = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Their Bear");
        Assert.Equal(P1, back.Controller);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void Don_andres_pumps_only_creatures_you_dont_own()
    {
        var game = Started();
        Put(game, Cards.Named("Don Andres, the Renegade"), 0);
        var stolen = Stolen(game, Bear("Their Bear"));
        var mine = Put(game, Bear(), 0);
        Settle(game);

        var theirs = Characteristics.Of(game.State, game.State.Object(stolen));
        Assert.Equal(4, theirs.Power);
        Assert.Contains("Deathtouch", theirs.Keywords);
        Assert.Contains("Pirate", theirs.Subtypes);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(mine)).Power);
    }
}
