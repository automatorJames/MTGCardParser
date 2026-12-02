using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-eighth engine round: supertypes gained, alternative costs permanents grant, and ripple.</summary>
public sealed class EngineRoundEightyEightTests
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

    static Game Started(string land, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static List<CastSpell> Casts(Game game, ObjectId card) =>
        game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == card).ToList();

    [Fact]
    public void ALandMadeSnowIsSnow()
    {
        // Arcum's Weathervane: "{2}, {T}: target nonsnow basic land becomes snow."
        var game = Started("Plains", 3);
        var vane = Put(game, Cards.Named("Arcum's Weathervane"), 0);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == vane), new PlayerId(0));
        game.ResolveStack();
        Assert.Single(game.BattlefieldOf(0), x => x.Card.IsLand && Characteristics.Of(game.State, x).Supertypes.Contains("Snow"));
    }

    [Fact]
    public void AnAlternativeCostAPermanentGrantsIsOffered()
    {
        // Fist of Suns: "you may pay {W}{U}{B}{R}{G} rather than pay the mana cost for spells you cast."
        var game = Started("Plains", 1);
        foreach (var land in new[] { "Island", "Swamp", "Mountain", "Forest" })
            Put(game, Cards.Basic(land), 0);
        var colossus = Put(game, Cards.Vanilla("Colossus", "{6}", 6, 6), 0, Zone.Hand);
        Assert.Empty(Casts(game, colossus));

        Put(game, Cards.Named("Fist of Suns"), 0);
        var cast = Assert.Single(Casts(game, colossus));
        Assert.True(cast.Alternative >= 1000);
        game.Take(cast, new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(colossus).Zone);
        Assert.Equal(5, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void RippleCastsTheSameNamedCardsFromTheTopForFree()
    {
        // Surging Aether, {3}{U}, ripple 4: "return target permanent to its owner's hand."
        var game = Started("Island");
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var second = Put(game, Cards.Named("Surging Aether"), 0, Zone.Hand);
        game.MoveToZone(second, Zone.Library, new PlayerId(0), position: 0);
        var first = Put(game, Cards.Named("Surging Aether"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, first)), new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(2, game.Log.OfType<SpellCast>().Count(x => x.Item.Description == "Surging Aether"));
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }
}
