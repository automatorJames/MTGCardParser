using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyThreeTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    // Batch 1032: after Ad Nauseam emptied its library the bot cast Spoils of the Vault twice, finding nothing.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Bot_doesnt_dig_in_an_empty_library(bool empty, bool nothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var spoils = Put(game, Cards.Named("Spoils of the Vault"), P0, Zone.Hand);
        if (empty)
            foreach (var id in game.State.Player(P0).Library.ToList())
                game.MoveToZone(id, Zone.Exile);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spoils);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }

    // Batch 1033: Kaldra Compleat's "whenever this creature deals combat damage to a creature, exile that creature" exiled
    // Murmuring Mystic from the graveyard, where it had died before the trigger went on the stack (rule 400.7).
    [Theory]
    [InlineData(9, Zone.Graveyard)]
    [InlineData(1, Zone.Exile)]
    public void Kaldra_compleat_doesnt_exile_a_creature_that_died(int damage, Zone where)
    {
        var game = Start();
        var kaldra = Put(game, Cards.Named("Kaldra Compleat"), P0, Zone.Battlefield);
        Settle(game);
        var germ = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0).Id;
        Assert.Equal(germ, game.State.Object(kaldra).AttachedTo);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);

        game.DealDamage(germ, TargetRef.Of(bears), damage, combat: true);
        Settle(game);

        Assert.Equal(where, game.State.Object(bears).Zone);
    }

    // Batch 1033: Urza's Saga's chapter III ("an artifact card with mana cost {0} or {1}") found Sewer-veillance Cam, {U}.
    [Fact]
    public void Urzas_saga_doesnt_find_a_colored_one_drop()
    {
        var saga = Cards.Named("Urza's Saga");
        var wanted = saga.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<SearchLibrary>().Single().Wanted.OfType<ObjectSelector>().Single();
        var game = Start();
        var cam = Put(game, Cards.Named("Sewer-veillance Cam"), P0, Zone.Library);
        var mox = Put(game, Cards.Named("Ornithopter"), P0, Zone.Library);

        Assert.False(Filters.Matches(game.State, wanted.Filter, game.State.Object(cam), P0, null));
        Assert.True(Filters.Matches(game.State, wanted.Filter, game.State.Object(mox), P0, null));
    }
}
