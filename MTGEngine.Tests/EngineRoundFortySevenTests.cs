using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The forty-seventh engine round: players chosen by qualifier and predicate ("each opponent who has three or more poison counters"), and "for each opponent, target … that player controls".</summary>
public sealed class EngineRoundFortySevenTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        foreach (var land in lands)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == card), new PlayerId(0));
        game.ResolveStack();
    }

    [Fact]
    public void FeedTheInfectionHitsOnlyOpponentsWithEnoughPoison()
    {
        var game = Started("Swamp", "Swamp", "Swamp", "Swamp", "Swamp");
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 4, 4), 1);
        var spell = Put(game, Cards.Named("Feed the Infection"), 0, Zone.Hand);
        Cast(game, spell);
        Assert.Equal(20, game.P1().Life);

        game.Emit(new PoisonChanged(new PlayerId(1), 3));
        var again = Put(game, Cards.Named("Feed the Infection"), 0, Zone.Hand);
        foreach (var land in game.BattlefieldOf(0).Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(land.Id));
        Cast(game, again);
        Assert.Equal(17, game.P1().Life);
        Assert.Equal(14, game.P0().Life);
    }

    [Fact]
    public void BlatantThieveryStealsATargetPermanentOfEachOpponent()
    {
        var game = Started("Island", "Island", "Island", "Swamp", "Swamp", "Swamp", "Swamp");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var thievery = Put(game, Cards.Named("Blatant Thievery"), 0, Zone.Hand);

        var cast = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == thievery);
        game.Take(cast, new PlayerId(0));
        // The target must be something the opponent controls.
        Assert.Equal(TargetRef.Of(bear), Assert.Single(Assert.Single(game.State.Stack).Targets));
        game.ResolveStack();

        Assert.Equal(new PlayerId(0), game.State.Object(bear).Controller);
    }
}

public sealed class ParadoxHazeTests
{
    [Fact]
    public void ParadoxHazeGivesOneExtraUpkeepNotEndless()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new PassiveAgent(), new PassiveAgent(), 0);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named("Paradox Haze"), new PlayerId(0), new PlayerId(0), Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, new PlayerId(0), attachToPlayer: new PlayerId(1));

        // "At the beginning of enchanted player's first upkeep each turn, that player gets an additional upkeep step after this step."
        game.PlayTurn(new PlayerId(1));

        Assert.Equal(2, game.Log.OfType<StepBegan>().Count(x => x.Step == Step.Upkeep && x.Player == new PlayerId(1)));
    }
}
