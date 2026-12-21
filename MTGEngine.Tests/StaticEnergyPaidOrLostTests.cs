using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Energy paid or lost this turn: "activate only if you've paid or lost four or more {e} this turn" (Izzet Generatorium) and
/// "this spell costs {1} less to cast for each {e} (energy counter) you've paid or lost this turn" (Blaster Hulk). Energy
/// gained doesn't count, nor an opponent's.
/// </summary>
public sealed class StaticEnergyPaidOrLostTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(new[] { 6, -3 }, false)]
    [InlineData(new[] { 6, -4 }, true)]
    [InlineData(new[] { 6, -2, -2 }, true)]
    [InlineData(new[] { 10 }, false)]
    public void Izzet_generatorium_draws_once_four_energy_went(int[] changes, bool offered)
    {
        var game = Started();
        var generatorium = Put(game, Cards.Named("Izzet Generatorium"), Zone.Battlefield);
        game.Emit(new EnergyChanged(P1, 5));
        game.Emit(new EnergyChanged(P1, -5));
        foreach (var delta in changes)
            game.Emit(new EnergyChanged(P0, delta));

        Assert.Equal(offered, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == generatorium));
    }

    [Fact]
    public void Blaster_hulk_costs_one_less_for_each_energy_paid()
    {
        var game = Started();
        var hulk = Put(game, Cards.Named("Blaster Hulk"), Zone.Hand);
        var before = game.CostToCast(game.State.Object(hulk), P0, game.State.Object(hulk).Card.ManaCost, null).ManaValue;
        game.Emit(new EnergyChanged(P0, 5));
        game.Emit(new EnergyChanged(P0, -3));

        Assert.Equal(before - 3, game.CostToCast(game.State.Object(hulk), P0, game.State.Object(hulk).Card.ManaCost, null).ManaValue);
    }
}
