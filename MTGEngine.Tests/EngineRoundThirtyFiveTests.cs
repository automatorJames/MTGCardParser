using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-fifth engine round: damage replacements that redirect, prevent all but some, replace damage with destruction, or scale it for a while.</summary>
public sealed class EngineRoundThirtyFiveTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        foreach (var land in new[] { "Plains", "Swamp", "Mountain", "Island" })
            for (var i = 0; i < 2; i++)
                Put(game, Cards.Basic(land), 0);
        return game;
    }

    static ObjectId Activate(Game game, ObjectId source, int player)
    {
        var ability = game.LegalActions(new PlayerId(player)).OfType<ActivateAbility>().First(x => x.Source == source);
        game.Take(ability, new PlayerId(player));
        game.ResolveStack();
        return source;
    }

    [Fact]
    public void TempleAltisaurPreventsAllBut1DamageToOtherDinosaurs()
    {
        var game = Started();
        Put(game, Cards.Named("Temple Altisaur"), 0);
        var raptor = Put(game, Cards.Vanilla("Raptor", "{1}{G}", 3, 3, "Dinosaur"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        game.DealDamage(bear, TargetRef.Of(raptor), 5, combat: false);

        Assert.Equal(1, game.State.Object(raptor).Damage);
        Assert.Contains(game.Log, x => x is DamagePrevented prevented && prevented.Amount == 4);
    }

    [Fact]
    public void JadeMonolithSendsTheNextDamageToItsController()
    {
        var game = Started();
        var monolith = Put(game, Cards.Named("Jade Monolith"), 0);
        var mine = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "The next time a source of your choice would deal damage to target creature this turn, that source deals that damage to you instead."
        Activate(game, monolith, 0);
        var shield = Assert.Single(game.State.ShieldList);
        Assert.True(shield.Redirects);
        // The greedy chooser picked the target creature and the source; damage from that source to that creature comes to its controller.
        var creature = Assert.Single(shield.To).Object.Value;
        var source = Assert.Single(shield.From);
        Assert.Contains(creature, new[] { mine, bear });

        game.DealDamage(source, TargetRef.Of(creature), 2, combat: false);

        Assert.Equal(0, game.State.Object(creature).Damage);
        Assert.Equal(18, game.P0().Life);
        Assert.Empty(game.State.ShieldList);
    }

    [Fact]
    public void MirrorwoodTreefolkSendsDamageToAnyTarget()
    {
        var game = Started();
        var treefolk = Put(game, Cards.Named("Mirrorwood Treefolk"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        Activate(game, treefolk, 0);
        game.DealDamage(bear, TargetRef.Of(treefolk), 2, combat: false);

        Assert.Equal(0, game.State.Object(treefolk).Damage);
        // The greedy chooser aimed it at the opponent or their creature.
        Assert.True(game.P1().Life == 18 || game.State.Object(bear).Damage == 2);
    }

    [Fact]
    public void KillSuitCultistDestroysInsteadOfDamaging()
    {
        var game = Started();
        var cultist = Put(game, Cards.Named("Kill-Suit Cultist"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 5, 5), 1);
        var knight = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2), 0);

        // "{b}, sacrifice this creature: the next time damage would be dealt to target creature this turn, destroy that creature instead."
        Activate(game, cultist, 0);
        Assert.Equal(Zone.Graveyard, game.State.Object(cultist).Zone);
        game.DealDamage(knight, TargetRef.Of(bear), 1, combat: false);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void CityOnFireTriplesDamageFromYourSources()
    {
        var game = Started();
        Put(game, Cards.Named("City on Fire"), 0);
        var knight = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        game.DealDamage(knight, TargetRef.Of(new PlayerId(1)), 2, combat: true);
        game.DealDamage(bear, TargetRef.Of(new PlayerId(0)), 2, combat: true);

        Assert.Equal(14, game.P1().Life);
        Assert.Equal(18, game.P0().Life);
    }

    [Fact]
    public void OverblazeDoublesATargetsDamageForTheTurn()
    {
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var overblaze = Put(game, Cards.Named("Overblaze"), 0, Zone.Hand);

        // "Each time target permanent would deal damage to a permanent or player this turn, it deals double that damage instead."
        game.Take(game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Single(x => x.Card == overblaze), new PlayerId(0));
        var target = Assert.Single(game.State.Stack).Targets[0].Object.Value;
        game.ResolveStack();
        Assert.Single(game.State.ShieldList, x => x.Modifier is not null);

        game.DealDamage(target, TargetRef.Of(new PlayerId(1)), 2, combat: true);
        Assert.Equal(16, game.P1().Life);

        // Next turn it's over.
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.DealDamage(target, TargetRef.Of(new PlayerId(1)), 2, combat: true);
        Assert.Equal(14, game.P1().Life);
    }
}
