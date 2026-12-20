using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"This spell costs {3} less to cast if it targets a creature that was dealt damage this turn" (Bitter Downfall), "… if it targets a creature card with mana value 3 or less" (Revoke Demise): the reduction holds only for such a target.</summary>
public sealed class CostIfTargetsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone)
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Bitter_downfall_is_cheaper_at_a_damaged_creature(bool damaged, bool castable)
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), 0, Zone.Battlefield);
        var downfall = Put(game, Cards.Named("Bitter Downfall"), 0, Zone.Hand);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Battlefield);
        if (damaged)
            game.Emit(new DamageDealt(bear, TargetRef.Of(bear), 1, false));

        Assert.Equal(castable, CanCast(game, downfall));
    }

    [Theory]
    [InlineData("Grizzly Bears", true)]
    [InlineData("Craw Wurm", false)]
    public void Revoke_demise_is_cheaper_at_a_cheap_creature_card(string dead, bool castable)
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Swamp"), 0, Zone.Battlefield);
        var revoke = Put(game, Cards.Named("Revoke Demise"), 0, Zone.Hand);
        Put(game, Cards.Named(dead), 0, Zone.Graveyard);

        Assert.Equal(castable, CanCast(game, revoke));
    }
}
