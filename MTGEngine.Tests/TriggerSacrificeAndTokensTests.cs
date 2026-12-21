using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Whenever you sacrifice kingpin or another creature" (once each turn), "whenever you create or sacrifice a token", "… target creature you control other than rosie cotton", and "whenever another artifact is put into your graveyard from the battlefield or an artifact card is put into your graveyard from anywhere other than the battlefield".</summary>
public sealed class TriggerSacrificeAndTokensTests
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
        return id;
    }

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

    static readonly TokenSpec Soldier = new(Types: ["Creature"], Subtypes: ["Soldier"], Power: new Fixed(1), Toughness: new Fixed(1));

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2, "Bear");

    static int Treasures(Game game) => game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Treasure"));

    [Fact]
    public void Kingpin_makes_treasure_for_the_first_creature_sacrificed_each_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Kingpin, Wilson Fisk"), 0);
        var first = Put(game, Bear(), 0);
        var second = Put(game, Bear(), 0);
        Settle(game);

        game.Sacrifice(P0, first);
        Settle(game);
        Assert.Equal(2, Treasures(game));

        game.Sacrifice(P0, second);
        Settle(game);
        Assert.Equal(2, Treasures(game));
    }

    [Fact]
    public void The_bats_drain_for_tokens_made_and_sacrificed()
    {
        var game = Started();
        Put(game, Cards.Named("Mirkwood Bats"), 0);
        Settle(game);

        game.CreateToken(Soldier, P0);
        Settle(game);
        Assert.Equal(19, game.State.Player(P1).Life);

        var soldier = game.BattlefieldOf(0).Single(x => x.IsToken).Id;
        game.Sacrifice(P0, soldier);
        Settle(game);
        Assert.Equal(18, game.State.Player(P1).Life);

        game.CreateToken(Soldier, P1);
        Settle(game);
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void Rosie_puts_the_counter_on_another_creature()
    {
        var game = Started();
        var rosie = Put(game, Cards.Named("Rosie Cotton of South Lane"), 0);
        Settle(game);
        var bear = Put(game, Bear(), 0);
        var before = game.State.Object(rosie).CountersOf("+1/+1");

        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        Settle(game);

        Assert.Equal(before, game.State.Object(rosie).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void The_auxiliary_counts_artifacts_reaching_your_graveyard_from_anywhere()
    {
        var game = Started();
        var auxiliary = Put(game, Cards.Named("Ultron's Auxiliary"), 0);
        var relic = Put(game, Cards.Basic("Forest") with { Name = "Relic", Types = ["Artifact"], Subtypes = [] }, 0);
        var inHand = Put(game, Cards.Basic("Forest") with { Name = "Trinket", Types = ["Artifact"], Subtypes = [] }, 0, Zone.Hand);
        var bear = Put(game, Bear(), 0);
        Settle(game);

        game.Destroy(relic);
        Settle(game);
        Assert.Equal(1, game.State.Object(auxiliary).CountersOf("+1/+1"));

        game.Discard(P0, inHand);
        Settle(game);
        Assert.Equal(2, game.State.Object(auxiliary).CountersOf("+1/+1"));

        game.Destroy(bear);
        Settle(game);
        Assert.Equal(2, game.State.Object(auxiliary).CountersOf("+1/+1"));
    }

    [Fact]
    public void Ultron_drains_for_an_opponents_artifact_only_if_it_is_yours()
    {
        var game = Started();
        Put(game, Cards.Named("Ultron the Annihilator"), 0);
        var theirs = Put(game, Cards.Basic("Forest") with { Name = "Relic", Types = ["Artifact"], Subtypes = [] }, 1);
        Settle(game);

        game.Destroy(theirs);
        Settle(game);
        Assert.Equal(20, game.State.Player(P1).Life);
    }
}
