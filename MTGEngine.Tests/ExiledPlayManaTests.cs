namespace MTGEngine.Tests;

public sealed class ExiledPlayManaTests
{
    static readonly PlayerId You = new(0);
    static readonly PlayerId Opponent = new(1);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)),
            Cards.DeckOf("B", (Cards.Vanilla("Knight", "{W}", 2, 2), 20)), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, You));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, You, You, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, You);
        return id;
    }

    [Theory]
    [InlineData("Klaw, Master of Sound", false)]
    [InlineData("Dream-Thief's Bandana", true)]
    public void FaceDownPermissionFollowsOnlyTheCardExiledByCombatDamage(string name, bool equipment)
    {
        var game = Started();
        var source = Put(game, Cards.Named(name));
        var dealer = equipment ? Put(game, Cards.Vanilla("Bear", "{G}", 2, 2)) : source;
        if (equipment)
            game.Emit(new Attached(source, dealer));
        var top = game.P1().Library[0];
        game.Emit(new DamageDealt(dealer, TargetRef.Of(Opponent), 2, false));
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
        game.Emit(new DamageDealt(dealer, TargetRef.Of(Opponent), 2, true));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var (permission, card) = Assert.Single(Game.Permitted(game.State, You));
        Assert.Equal(top, card.Id);
        Assert.Equal(Zone.Exile, card.Zone);
        Assert.True(card.FaceDown);
        Assert.True(card.IsKnownTo(You));
        Assert.False(card.IsKnownTo(Opponent));
        Assert.Null(permission.ExpiresAfterTurn);
        Assert.True(permission.AnyMana);
        Assert.DoesNotContain(game.LegalActions(You), a => a is CastSpell cast && cast.Card == top);
        game.Emit(new ManaAdded(You, Color.Red, 1));
        Assert.Contains(game.LegalActions(You), a => a is CastSpell cast && cast.Card == top);
        game.MoveToZone(top, Zone.Graveyard);
        game.MoveToZone(top, Zone.Exile);
        Assert.Empty(Game.Permitted(game.State, You));
    }

    [Fact]
    public void InsightGivesAnyManaForAllThreeCardsThroughYourNextTurn()
    {
        var game = Started();
        var insight = Put(game, Cards.Named("Bloodsoaked Insight // Sanguine Morass"), Zone.Hand);
        var top = game.P1().Library.Take(3).ToList();
        game.Emit(new ManaAdded(You, Color.Red, 7));
        game.Take(Assert.Single(game.LegalActions(You).OfType<CastSpell>(), a => a.Card == insight), You);
        game.ResolveStack();
        var grants = Game.Permitted(game.State, You).ToList();
        Assert.Equal(3, grants.Count);
        Assert.All(grants, grant =>
        {
            Assert.Contains(grant.Card.Id, top);
            Assert.False(grant.Card.FaceDown);
            Assert.True(grant.Permission.AnyMana);
            Assert.Equal(Interpreter.UntilEndOfNextTurnOf(You), grant.Permission.ExpiresAfterTurn);
        });
        Assert.Empty(Game.Permitted(game.State, Opponent));
    }
}
