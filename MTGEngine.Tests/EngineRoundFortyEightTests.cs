using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-eighth engine round: triggers on activating an ability of a kind (not a mana ability, a loyalty ability).</summary>
public sealed class EngineRoundFortyEightTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        return game;
    }

    [Fact]
    public void BurningTreeShamanPunishesActivatedAbilitiesThatArentManaAbilities()
    {
        var game = Started();
        Put(game, Cards.Named("Burning-Tree Shaman"), 0);
        var tim = Put(game, Cards.Named("Prodigal Sorcerer"), 1);

        var ping = game.LegalActions(new PlayerId(1)).OfType<ActivateAbility>().Single(x => x.Source == tim);
        game.Take(ping, new PlayerId(1));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        // Tim pinged someone for 1; the shaman dealt 1 to Tim's controller.
        Assert.Equal(19, game.P1().Life - (game.Log.OfType<DamageDealt>().Any(x => x.Target == TargetRef.Of(new PlayerId(1)) && x.Source == tim) ? -1 : 0));
    }

    [Fact]
    public void AjaniUnrelentingMakesACadetForLoyaltyAbilitiesOnly()
    {
        var game = Started();
        var ajani = Put(game, Cards.Named("Ajani Unrelenting"), 0);
        var tim = Put(game, Cards.Named("Prodigal Sorcerer"), 0);

        game.Take(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().Single(x => x.Source == tim), new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Card.IsToken);

        game.Take(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().First(x => x.Source == ajani), new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Contains(game.BattlefieldOf(0), x => x.Card.IsToken && string.Equals(x.Card.Name, "cadet", StringComparison.OrdinalIgnoreCase));
    }
}
