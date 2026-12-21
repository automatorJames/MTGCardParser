using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>A bound on a characteristic before who controls the group: "this ability costs {1} less to activate for each creature with power 4 or greater your opponents control" (Grim Giganotosaurus).</summary>
public sealed class StaticBoundBeforeControllerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, player);
        return id;
    }

    [Theory]
    [InlineData("{7}{B}{G}", true)]
    [InlineData("{6}{B}{G}", false)]
    public void Grim_giganotosaurus_costs_one_less_for_each_big_opposing_creature(string mana, bool offered)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var dinosaur = Put(game, Cards.Named("Grim Giganotosaurus"), P0);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Vanilla("Ox", "{3}{W}", 4, 4), P1);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 3, 3), P1);
        Put(game, Cards.Vanilla("Giant", "{4}{G}", 5, 5), P0);
        var cost = ManaCost.Parse(mana);
        foreach (var (color, amount) in cost.Colored)
            game.Emit(new ManaAdded(P0, color, amount));
        game.Emit(new ManaAdded(P0, null, cost.Generic));

        Assert.Equal(offered, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == dinosaur));
    }
}
