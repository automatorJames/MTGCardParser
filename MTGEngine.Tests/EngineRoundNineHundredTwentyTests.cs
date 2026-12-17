using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty (a checkpoint), from harness playtests: Cephalid Coliseum's threshold ability is
/// offered and logged by its printed text, not "Sequence"; and the bot keeps a last land in hand only when it has the lands
/// for the costliest card still in its library (three Plains after Pox and Eternal Dragon in the deck: it plays the land).
/// </summary>
public sealed class EngineRoundNineHundredTwentyTests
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

    static Game Started(params (CardDefinition Card, int Count)[] library)
    {
        var deck = library.Length > 0 ? library : [(Cards.Basic("Plains"), 30)];
        var game = GameExtensions.Started(Cards.DeckOf("A", deck), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Cephalid_coliseums_threshold_ability_is_offered_by_its_text()
    {
        var game = Started();
        var coliseum = Put(game, Cards.Named("Cephalid Coliseum"));
        Put(game, Cards.Basic("Island"));
        foreach (var _ in Enumerable.Range(0, 7))
            Put(game, Cards.Basic("Island"), Zone.Graveyard);
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == coliseum).ToList();
        Assert.Contains(offered, a => a.Text.Contains("draws three cards"));
        Assert.DoesNotContain(offered, a => a.Text.Contains("Sequence"));
    }

    [Fact]
    public void A_last_land_is_played_while_the_library_holds_a_costlier_card()
    {
        var game = Started((Cards.Basic("Plains"), 20), (Cards.Named("Eternal Dragon"), 4));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Plains"));
        Put(game, Cards.Basic("Plains"), Zone.Hand);
        Assert.False(Restraint.HoldLastLand(game.State, P0));
    }

    [Fact]
    public void A_last_land_stays_in_hand_with_lands_for_everything_in_the_library()
    {
        var game = Started((Cards.Basic("Plains"), 20), (Cards.Vanilla("Bear", "{1}{W}", 2, 2), 4));
        // (Two lands to spare beyond the two-drops: engine round 926.)
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Plains"));
        Put(game, Cards.Basic("Plains"), Zone.Hand);
        Assert.True(Restraint.HoldLastLand(game.State, P0));
    }
}
