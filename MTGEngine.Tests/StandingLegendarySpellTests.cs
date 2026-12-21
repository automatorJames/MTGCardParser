namespace MTGEngine.Tests;

/// <summary>
/// "You may cast a legendary sorcery only if you control a legendary creature or planeswalker" (205.4d): Urza's Ruinous Blast
/// waits for a legendary creature.
/// </summary>
public sealed class StandingLegendarySpellTests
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

    [Fact]
    public void A_legendary_sorcery_needs_a_legendary_creature_or_planeswalker()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new GreedyAgent(), new GreedyAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Basic("Plains"));
        var blast = Put(game, Cards.Named("Urza's Ruinous Blast"), Zone.Hand);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == blast);

        Put(game, Cards.Named("Isamaru, Hound of Konda"));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == blast);
    }
}
