using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-first engine round: activated and triggered abilities on the stack as targets, to counter, copy, or give new targets.</summary>
public sealed class EngineRoundThirtyOneTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
        {
            Put(game, Cards.Basic("Island"), 0);
            Put(game, Cards.Basic("Mountain"), 0);
        }
        return game;
    }

    /// <summary>Player 1's Prodigal Sorcerer pings player 0: an activated ability with one target on the stack.</summary>
    static StackItem Ping(Game game)
    {
        var tim = Put(game, Cards.Named("Prodigal Sorcerer"), 1);
        var ping = game.LegalActions(new PlayerId(1)).OfType<ActivateAbility>().Single(x => x.Source == tim);
        game.Take(ping, new PlayerId(1));
        var item = Assert.Single(game.State.Stack);
        Assert.Equal(StackKind.Activated, item.Kind);
        Assert.Equal(TargetRef.Of(new PlayerId(0)), Assert.Single(item.Targets));
        return item;
    }

    [Fact]
    public void StifleCountersAnActivatedAbility()
    {
        var game = Started();
        var ping = Ping(game);
        var stifle = Put(game, Cards.Named("Stifle"), 0, Zone.Hand);

        var cast = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == stifle);
        game.Take(cast, new PlayerId(0));
        var spell = game.State.Stack.Single(x => x.Spell == stifle);
        Assert.Equal(TargetRef.OfAbility(ping.Id), Assert.Single(spell.Targets));

        game.ResolveStack();
        Assert.Empty(game.State.Stack);
        Assert.Contains(game.Log, x => x is Countered countered && countered.StackId == ping.Id);
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void StifleHasNoTargetWithoutAnAbilityOnTheStack()
    {
        var game = Started();
        var stifle = Put(game, Cards.Named("Stifle"), 0, Zone.Hand);
        Put(game, Cards.Named("Prodigal Sorcerer"), 1);

        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == stifle);
    }

    [Fact]
    public void RerouteChangesTheTargetOfAnAbility()
    {
        var game = Started();
        var ping = Ping(game);
        var reroute = Put(game, Cards.Named("Reroute"), 0, Zone.Hand);

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == reroute), new PlayerId(0));
        game.ResolveStack();

        // The ping was pointed somewhere else by its new chooser and resolved there.
        Assert.Equal(20, game.P0().Life);
        Assert.Contains(game.Log, x => x is TargetsChanged changed && changed.StackId == ping.Id);
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Target != TargetRef.Of(new PlayerId(0)));
    }

    [Fact]
    public void StrionicResonatorCopiesATriggeredAbilityWithNewTargets()
    {
        var game = Started();
        var resonator = Put(game, Cards.Named("Strionic Resonator"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{3}{G}", 5, 5), 1);
        var otherBear = Put(game, Cards.Vanilla("Other Bear", "{3}{G}", 5, 5), 1);
        Put(game, Cards.Named("Flametongue Kavu"), 0);
        game.CheckStateAndTriggers();
        var trigger = Assert.Single(game.State.Stack);
        Assert.Equal(StackKind.Triggered, trigger.Kind);

        var copy = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == resonator);
        game.Take(copy, new PlayerId(0));
        Assert.Equal(TargetRef.OfAbility(trigger.Id), Assert.Single(game.State.Stack.Single(x => x.Source == resonator).Targets));
        game.ResolveStack();

        // The trigger and its copy each dealt their four damage to a bear (the copy may point at the same one).
        Assert.Contains(game.Log, x => x is SpellCopied copied && copied.Item.Kind == StackKind.Triggered);
        Assert.Equal(2, game.Log.OfType<DamageDealt>().Count(x => x.Target.Object == bear || x.Target.Object == otherBear));
        Assert.True(game.State.Object(bear).Zone == Zone.Graveyard || game.State.Object(otherBear).Zone == Zone.Graveyard);
    }

    [Fact]
    public void SummaryDismissalCountersEveryAbility()
    {
        var game = Started();
        var ping = Ping(game);
        var dismissal = Put(game, Cards.Named("Summary Dismissal"), 0, Zone.Hand);

        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == dismissal), new PlayerId(0));
        game.ResolveStack();

        Assert.Empty(game.State.Stack);
        Assert.Contains(game.Log, x => x is Countered countered && countered.StackId == ping.Id);
        Assert.Equal(20, game.P0().Life);
    }
}
