using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-sixth engine round: gift, tribute, and "if evidence was collected".</summary>
public sealed class EngineRoundSixtySixTests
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

    static Game Started(string land, IDecisionMaker second = null, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void APromisedGiftIsGivenFirstAndChangesTheSpell()
    {
        var game = Started("Island");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var torch = Put(game, Cards.Named("Blazing Torch"), 1);
        var maw = Put(game, Cards.Named("Into the Flood Maw"), 0, Zone.Hand);

        // The greedy caster promises the gift: the opponent gets a tapped 1/1 Fish before the spell's effect, which then may bounce any nonland permanent.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == maw), new PlayerId(0));
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("GiftPromised"));
        var fish = Assert.Single(game.BattlefieldOf(1), x => x.IsToken);
        Assert.Contains("Fish", fish.Card.Subtypes);
        Assert.True(fish.Tapped);
        Assert.Single(new[] { bear, torch }, id => game.State.Object(id).Zone == Zone.Hand);
    }

    [Fact]
    public void TributeNotPaidMakesTheFanaticFastAndBig()
    {
        // A passive opponent never pays tribute.
        var game = Started("Forest");
        var fanatic = Put(game, Cards.Named("Fanatic of Xenagos"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal("NotPaid", game.State.Object(fanatic).Chosen("Tribute"));
        Assert.Equal(0, game.State.Object(fanatic).CountersOf("+1/+1"));
        var traits = Characteristics.Of(game.State, game.State.Object(fanatic));
        Assert.Equal(4, traits.Power);
        Assert.True(traits.HasKeyword("Haste"));

        // A greedy opponent pays it: a counter, and no haste.
        var paid = Started("Forest", new GreedyAgent(attacks: false));
        var other = Put(paid, Cards.Named("Fanatic of Xenagos"), 0);
        paid.CheckStateAndTriggers();
        paid.ResolveStack();
        Assert.Equal("Paid", paid.State.Object(other).Chosen("Tribute"));
        Assert.Equal(1, paid.State.Object(other).CountersOf("+1/+1"));
        Assert.False(Characteristics.Of(paid.State, paid.State.Object(other)).HasKeyword("Haste"));
    }

    [Fact]
    public void CollectedEvidenceChangesTheSacrifice()
    {
        var game = Started("Swamp");
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Vanilla("Dead Bear", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        var confession = Put(game, Cards.Named("Extract a Confession"), 0, Zone.Hand);

        // The greedy caster collects evidence 6 (three bears): "instead each opponent sacrifices a creature with the greatest power among creatures they control."
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == confession), new PlayerId(0));
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("EvidenceCollected"));
        Assert.Equal(3, game.State.Objects.Values.Count(x => x.Card.Name == "Dead Bear" && x.Zone == Zone.Exile));
        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

}
