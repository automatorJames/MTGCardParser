using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-sixth engine round: lasting effects that end on an event, and targets controlled by the same player.</summary>
public sealed class EngineRoundEightySixTests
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
    public void AnEffectLastsUntilAPlayerCastsACreatureSpell()
    {
        // Soul Sculptor: "{1}{W}, {T}: target creature becomes an enchantment and loses all abilities until a player casts a creature spell."
        var game = Started("Plains");
        var sculptor = Put(game, Cards.Named("Soul Sculptor"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == sculptor), new PlayerId(0));
        game.ResolveStack();

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Contains("Enchantment", traits.Types);
        Assert.False(traits.IsCreature);

        // Casting a creature spell ends it.
        var soldier = Put(game, Cards.Vanilla("Soldier", "{1}{W}", 2, 2), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, soldier)), new PlayerId(0));
        game.ResolveStack();
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).IsCreature);
        Assert.DoesNotContain("Enchantment", Characteristics.Of(game.State, game.State.Object(bear)).Types);
    }

    [Fact]
    public void TwoTargetsControlledByTheSamePlayerShareAController()
    {
        // Barrin's Spite, {2}{U}{B}: "choose two target creatures controlled by the same player. their controller chooses and sacrifices one of them. return the other to its owner's hand."
        var game = Started("Island", 2);
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 1);
        var spite = Put(game, Cards.Named("Barrin's Spite"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, spite)), new PlayerId(0));

        var targets = game.Log.OfType<SpellCast>().Last().Item.Targets;
        Assert.Equal(2, targets.Count);
        Assert.Single(targets.Select(x => game.State.Object(x.Object.Value).Controller).Distinct());
        game.ResolveStack();
    }
}
