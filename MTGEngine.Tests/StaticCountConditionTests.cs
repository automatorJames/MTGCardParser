using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Count conditions: "two or more equipment are attached to it" (Balan, Wandering Knight), "there are at least three zombie
/// creature cards in your graveyard" (Tomb Tyrant), "there are four or more lore counters among sagas you control" (Tom
/// Bombadil) and "there are thirty or more counters among artifacts and creatures you control" (Lux Artillery).
/// </summary>
public sealed class StaticCountConditionTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Balan_has_double_strike_with_two_equipment(int equipment, bool strikes)
    {
        var game = Started();
        var balan = Put(game, Cards.Named("Balan, Wandering Knight"));
        foreach (var _ in Enumerable.Range(0, equipment))
            game.Emit(new Attached(Put(game, Cards.Named("Bonesplitter")), balan));

        Assert.Equal(strikes, Has(game, balan, "DoubleStrike"));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Tomb_tyrant_activates_with_three_zombie_cards_in_your_graveyard(int zombies, bool activatable)
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Swamp"));
        var tyrant = Put(game, Cards.Named("Tomb Tyrant"));
        foreach (var _ in Enumerable.Range(0, zombies))
            Put(game, Cards.Named("Gravecrawler"), Zone.Graveyard);

        Assert.Equal(activatable, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == tyrant));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Tom_bombadil_is_protected_by_four_lore_counters_among_sagas(int lore, bool protectedByLore)
    {
        var game = Started();
        var tom = Put(game, Cards.Named("Tom Bombadil"));
        var first = Put(game, Cards.Named("History of Benalia"));
        var second = Put(game, Cards.Named("History of Benalia"));
        // (A saga enters with a lore counter.)
        var already = game.State.Object(first).CountersOf("lore") + game.State.Object(second).CountersOf("lore");
        game.Emit(new CountersChanged(second, "lore", lore - already));

        Assert.Equal(protectedByLore, Has(game, tom, "Hexproof") && Has(game, tom, "Indestructible"));
    }

    [Theory]
    [InlineData(30, 10)]
    [InlineData(29, 0)]
    public void Lux_artillery_fires_with_thirty_counters_among_your_artifacts_and_creatures(int counters, int damage)
    {
        var game = Started();
        Put(game, Cards.Named("Lux Artillery"));
        var bear = Put(game, Cards.Named("Grizzly Bears"));
        var splitter = Put(game, Cards.Named("Bonesplitter"));
        game.Emit(new CountersChanged(bear, "+1/+1", counters - 10));
        game.Emit(new CountersChanged(splitter, "charge", 10));
        var life = game.State.Player(new PlayerId(1)).Life;

        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(life - damage, game.State.Player(new PlayerId(1)).Life);
    }
}
