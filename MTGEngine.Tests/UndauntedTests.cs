using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>Undaunted ("this spell costs {1} less to cast for each opponent"): with one opponent, {1} less (Coastal Breach, {6}{u}, for six lands).</summary>
public sealed class UndauntedTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Undaunted_takes_one_off_the_cost_with_one_opponent(int islands, bool castable)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < islands; i++)
            Put(game, Cards.Basic("Island"));
        var breach = Put(game, Cards.Named("Coastal Breach"), Zone.Hand);

        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == breach));
    }
}
