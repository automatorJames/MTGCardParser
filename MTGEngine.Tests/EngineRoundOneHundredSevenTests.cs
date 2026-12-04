using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seven: cleave ("you may cast this spell for its cleave cost. if you do, remove the
/// words in square brackets"), with the card's second reading from the lowering, and "your maximum hand size is
/// reduced by three for the rest of the game".
/// </summary>
public sealed class EngineRoundOneHundredSevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var land in lands)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static int TappedLands(Game game) => game.BattlefieldOf(0).Count(x => x.Tapped && x.Card.IsLand);

    [Fact]
    public void ParasiticGraspCleavedTargetsAnyCreature()
    {
        // "{this} deals 3 damage to target [human] creature. you gain 3 life." with cleave {1}{b}{b}.
        var game = Started("Swamp", "Swamp", "Swamp");
        var ox = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1);
        var grasp = Put(game, Cards.Named("Parasitic Grasp"), 0, Zone.Hand);
        var life = game.P0().Life;

        // No human to target: only the cleave cast is offered.
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == grasp).ToList();
        var cleave = Assert.Single(casts);
        Assert.Equal(Game.CleaveCast, cleave.Alternative);

        game.Take(cleave, P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        Assert.Equal(life + 3, game.P0().Life);
        Assert.Equal(3, TappedLands(game));
        Assert.Equal(Zone.Graveyard, game.State.Object(grasp).Zone);
    }

    [Fact]
    public void ParasiticGraspIsNotOfferedCleavedWithoutItsCleaveCost()
    {
        var game = Started("Swamp", "Swamp");
        Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1);
        var grasp = Put(game, Cards.Named("Parasitic Grasp"), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == grasp);
    }

    [Fact]
    public void PathOfPerilCleavedDestroysEveryCreature()
    {
        // "Destroy all creatures [with mana value 2 or less]." with cleave {4}{w}{b}.
        var game = Started("Swamp", "Swamp", "Swamp", "Swamp", "Swamp", "Plains");
        var small = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1);
        var large = Put(game, Cards.Vanilla("Giant", "{3}{G}{G}", 5, 5), 1);
        var path = Put(game, Cards.Named("Path of Peril"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == path && x.Alternative == Game.CleaveCast), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(small).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(large).Zone);
        Assert.Equal(6, TappedLands(game));
    }

    [Fact]
    public void PathOfPerilUncleavedSparesTheLargeCreature()
    {
        var game = Started("Swamp", "Swamp", "Swamp");
        var small = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1);
        var large = Put(game, Cards.Vanilla("Giant", "{3}{G}{G}", 5, 5), 1);
        var path = Put(game, Cards.Named("Path of Peril"), 0, Zone.Hand);

        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == path), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(small).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(large).Zone);
    }

    [Fact]
    public void LanternFlareCleavedDealsTheXItWasCastFor()
    {
        // "{this} deals x damage to target creature or planeswalker and you gain x life. [x is the number of creatures you control.]" with cleave {x}{r}{w}.
        var game = Started("Mountain", "Plains", "Plains", "Plains", "Plains");
        var giant = Put(game, Cards.Vanilla("Giant", "{3}{G}{G}", 5, 5), 1);
        var flare = Put(game, Cards.Named("Lantern Flare"), 0, Zone.Hand);
        var life = game.P0().Life;

        var cleave = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == flare && x.Alternative == Game.CleaveCast);
        Assert.Equal(3, cleave.MaxX);
        game.Take(cleave, P0);
        game.ResolveStack();
        var x = TappedLands(game) - 2;
        Assert.InRange(x, 1, 3);
        Assert.Equal(life + x, game.P0().Life);
        Assert.Equal(x, game.State.Object(giant).Damage);
    }

    [Fact]
    public void InspiredIdeaLowersItsCastersHandSizeForGoodUnlessCleaved()
    {
        // "Draw three cards. [your maximum hand size is reduced by three for the rest of the game.]" with cleave {3}{u}{u}.
        var game = Started("Island", "Island", "Island");
        var idea = Put(game, Cards.Named("Inspired Idea"), 0, Zone.Hand);
        var hand = game.P0().Hand.Count;
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == idea), P0);
        game.ResolveStack();
        Assert.Equal(hand - 1 + 3, game.P0().Hand.Count);
        Assert.Contains(game.State.LifeGainBanList, x => x.Action == Game.HandSizeChange + "-3" && x.Players.Contains(P0) && x.ExpiresAfterTurn is null);

        var cleaved = Started("Island", "Island", "Island", "Island", "Island");
        var second = Put(cleaved, Cards.Named("Inspired Idea"), 0, Zone.Hand);
        cleaved.Take(cleaved.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == second && x.Alternative == Game.CleaveCast), P0);
        cleaved.ResolveStack();
        Assert.DoesNotContain(cleaved.State.LifeGainBanList, x => x.Action?.StartsWith(Game.HandSizeChange) == true);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockersButTheOneWhoseCleavedTextDidNotLower()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Parasitic Grasp", "Fierce Retribution", "Lantern Flare", "Inspired Idea", "Wash Away", "Path of Peril" })
            report.Add(Cards.Rules(name));
        Assert.Empty(report.Blocked);

        report.Add(Cards.Rules("Alchemist's Gambit"));
        Assert.Contains("Keyword.Cleave", Assert.Single(report.Blocked).Item2);
    }
}
