using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-seventh engine round: casting with mana of any type under a permission, casting from the graveyard for another cost or during your turns, and playing cards exiled with a permanent.</summary>
public sealed class EngineRoundThirtySevenTests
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

    static Game Started(params string[] lands)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        foreach (var land in lands)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static List<CastSpell> Offers(Game game, ObjectId card) =>
        game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == card).ToList();

    [Fact]
    public void HostageTakerCastsTheExiledCreatureWithManaOfAnyType()
    {
        var game = Started("Plains", "Plains");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Named("Hostage Taker"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        var permission = Assert.Single(game.State.PermissionList);
        Assert.True(permission.AnyMana);

        // {1}{G} paid with two Plains.
        game.Take(Assert.Single(Offers(game, bear)), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(new PlayerId(0), game.State.Object(bear).Controller);
        Assert.Equal(2, game.Log.OfType<TappedForMana>().Count());
    }

    [Fact]
    public void WorldheartPhoenixIsCastFromTheGraveyardForFiveColors()
    {
        var game = Started("Plains", "Island", "Swamp", "Mountain", "Forest");
        var phoenix = Put(game, Cards.Named("Worldheart Phoenix"), 0, Zone.Graveyard);

        game.Take(Assert.Single(Offers(game, phoenix)), new PlayerId(0));
        Assert.Equal(Zone.Stack, game.State.Object(phoenix).Zone);
        Assert.Equal(5, game.Log.OfType<TappedForMana>().Count());
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(phoenix).Zone);

        // Not with the wrong colors.
        var poor = Started("Plains", "Plains", "Plains", "Plains", "Plains");
        var stuck = Put(poor, Cards.Named("Worldheart Phoenix"), 0, Zone.Graveyard);
        Assert.Empty(Offers(poor, stuck));
    }

    [Fact]
    public void GisaAndGeralfLetYouCastZombiesFromYourGraveyard()
    {
        var game = Started("Swamp", "Swamp");
        Put(game, Cards.Named("Gisa and Geralf"), 0);
        var zombie = Put(game, Cards.Vanilla("Shambler", "{1}{B}", 2, 2, "Zombie"), 0, Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{B}", 2, 2), 0, Zone.Graveyard);

        Assert.Single(Offers(game, zombie));
        Assert.Empty(Offers(game, bear));

        game.Take(Offers(game, zombie)[0], new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(zombie).Zone);
    }

    [Fact]
    public void NightveilSpecterLetsYouPlayWhatItExiled()
    {
        var game = Started();
        var specter = Put(game, Cards.Named("Nightveil Specter"), 0);

        game.DealDamage(specter, TargetRef.Of(new PlayerId(1)), 2, combat: true);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var exiled = Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile);
        Assert.True(exiled.Card.IsLand);
        var play = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<PlayLand>(), x => x.Card == exiled.Id);
        game.Take(play, new PlayerId(0));
        Assert.Equal(Zone.Battlefield, game.State.Object(exiled.Id).Zone);
        Assert.Equal(new PlayerId(0), game.State.Object(exiled.Id).Controller);
    }
}
