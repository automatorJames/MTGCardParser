using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Conditions on a group having something in common: "activate only if you control three or more lands with the same name"
/// (Endless Atlas), "this spell costs {2} less to cast if you control at least two creatures that share a creature type"
/// (Synchronized Eviction).
/// </summary>
public sealed class StaticSharingConditionTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData("Island", true)]
    [InlineData("Forest", false)]
    public void Endless_atlas_draws_with_three_lands_of_one_name(string third, bool activatable)
    {
        var game = Started();
        var atlas = Put(game, Cards.Named("Endless Atlas"), P0);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic(third), P0);
        // An opponent's island doesn't count toward yours.
        Put(game, Cards.Basic("Island"), P1);

        Assert.Equal(activatable, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == atlas));
    }

    [Theory]
    [InlineData("Grizzly Bears", true)]
    [InlineData("Craw Wurm", false)]
    public void Synchronized_eviction_is_cheaper_with_two_creatures_of_a_type(string second, bool castable)
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P0);
        Put(game, Cards.Named(second), P0);
        Put(game, Cards.Named("Grizzly Bears"), P1);
        var eviction = Put(game, Cards.Named("Synchronized Eviction"), P0, Zone.Hand);

        // {4}{U} less {2}: three islands.
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == eviction));
    }
}
