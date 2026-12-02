using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-ninth engine round: renown, "second from the top", impending.</summary>
public sealed class EngineRoundEightyNineTests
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
    public void RenownGrowsOnceOnCombatDamageToAPlayer()
    {
        // Consul's Lieutenant, renown 1.
        var game = Started("Plains");
        var lieutenant = Put(game, Cards.Named("Consul's Lieutenant"), 0);
        game.Emit(new DamageDealt(lieutenant, TargetRef.Of(new PlayerId(1)), 2, true));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(lieutenant).CountersOf("+1/+1"));
        Assert.True(Filters.Designated(game.State, game.State.Object(lieutenant), "Renowned"));

        game.Emit(new DamageDealt(lieutenant, TargetRef.Of(new PlayerId(1)), 3, true));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(lieutenant).CountersOf("+1/+1"));
    }

    [Fact]
    public void SecondFromTheTopIsSecond()
    {
        // Chronostutter, {5}{U}: "put target creature into its owner's library second from the top."
        var game = Started("Island", 6);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var stutter = Put(game, Cards.Named("Chronostutter"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, stutter)), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Library, game.State.Object(bear).Zone);
        Assert.Equal(bear, game.P1().Library[1]);
    }

    [Fact]
    public void ADelayedTriggerAboutACardStaysAboutThatCardAtTheUpkeep()
    {
        // Grinning Totem: "{2}, {T}, sacrifice this artifact: search target opponent's library for a card and exile it. … until the beginning of your next upkeep,
        // you may play that card. at the beginning of your next upkeep, if you haven't played it, put it into its owner's graveyard."
        var game = Started("Island", 3);
        var totem = Put(game, Cards.Named("Grinning Totem"), 0);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == totem), new PlayerId(0));
        game.ResolveStack();
        var taken = Assert.Single(game.Log.OfType<ZoneMoved>(), x => x.To == Zone.Exile && x.From == Zone.Library).Object;
        Assert.Equal(new PlayerId(1), game.State.Object(taken).Owner);

        game.PlayTurn(new PlayerId(1));
        game.PlayTurn(new PlayerId(0));
        Assert.Equal(Zone.Graveyard, game.State.Object(taken).Zone);
        Assert.DoesNotContain(game.Log, x => x is EffectSkipped);
    }

    [Fact]
    public void ImpendingEntersWithTimeCountersAndIsNotACreatureUntilTheyAreGone()
    {
        // Overlord of the Hauntwoods, {3}{G}{G}, impending 4—{1}{G}{G}: "at the beginning of your end step, remove a time counter from it."
        var game = Started("Forest", 3);
        var overlord = Put(game, Cards.Named("Overlord of the Hauntwoods"), 0, Zone.Hand);
        var cast = Assert.Single(Casts(game, overlord));
        Assert.Equal(-35, cast.Alternative);
        game.Take(cast, new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(Zone.Battlefield, game.State.Object(overlord).Zone);
        Assert.Equal(4, game.State.Object(overlord).CountersOf("time"));
        var traits = Characteristics.Of(game.State, game.State.Object(overlord));
        Assert.False(traits.IsCreature);
        Assert.Contains("Enchantment", traits.Types);

        game.PlayTurn(new PlayerId(0));
        Assert.Equal(3, game.State.Object(overlord).CountersOf("time"));
    }
}
