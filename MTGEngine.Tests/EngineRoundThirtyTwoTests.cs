using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-second engine round: mana restrictions on the mana a trigger, loyalty ability, granted ability or powerstone makes.</summary>
public sealed class EngineRoundThirtyTwoTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        return game;
    }

    static EffectContext Context(Game game, ObjectId source) =>
        new(game, new PlayerId(0), source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static readonly CardDefinition Trinket = new("Trinket", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []);

    static bool CanPayFor(Game game, ObjectId spell, string cost = "{1}") =>
        ManaPayment.CanPay(game.State, new PlayerId(0), ManaCost.Parse(cost), purpose: new ManaPayment.Purpose(Spell: game.State.Object(spell)));

    [Fact]
    public void ATriggersManaCarriesTheRestrictionThatFollowsIt()
    {
        var turbine = Cards.Named("Thran Turbine");
        // "At the beginning of your upkeep, you may add {c}{c}. This mana can't be spent to cast spells." is one ability, not a trigger and a static.
        var trigger = Assert.Single(turbine.Abilities.OfType<TriggeredAbility>());
        Assert.IsType<Sequence>(trigger.Effect);
        Assert.DoesNotContain(turbine.Abilities, a => a is StaticAbility { Effect: ManaRestriction });

        var game = Started();
        var source = Put(game, turbine, 0);
        var creature = Put(game, Cards.Vanilla("Bear", "{1}", 2, 2), 0, Zone.Hand);
        Interpreter.Execute(trigger.Effect, Context(game, source));

        Assert.Equal(2, game.P0().RestrictedList.Sum(x => x.Amount));
        Assert.False(CanPayFor(game, creature));
        Assert.True(ManaPayment.CanPay(game.State, new PlayerId(0), ManaCost.Parse("{1}"), purpose: new ManaPayment.Purpose(Activating: game.State.Object(source))));
    }

    [Fact]
    public void APowerstonesManaCantCastNonartifactSpells()
    {
        var game = Started();
        Put(game, Cards.Named("Horned Stoneseeker"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var powerstone = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        Assert.Equal("Powerstone", powerstone.Card.Name);
        Assert.True(powerstone.Tapped);
        Assert.Contains(powerstone.Card.Abilities, a => a is StaticAbility { Effect: ManaRestriction });
        game.Emit(new Untapped(powerstone.Id));

        var creature = Put(game, Cards.Vanilla("Bear", "{1}", 2, 2), 0, Zone.Hand);
        var trinket = Put(game, Trinket, 0, Zone.Hand);
        Assert.False(CanPayFor(game, creature));
        Assert.True(CanPayFor(game, trinket));
        // The card's own copy of the reminder isn't an ability of its own.
        Assert.DoesNotContain(Cards.Named("Horned Stoneseeker").Abilities, a => a is StaticAbility { Effect: ManaRestriction });
    }

    [Fact]
    public void AGrantedManaAbilityCarriesItsRestrictionToEachCreature()
    {
        var game = Started();
        Put(game, Cards.Named("Battery Bearer"), 0);
        Put(game, Cards.Vanilla("Helper", "{1}", 1, 1), 0);
        var creature = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var trinket = Put(game, Trinket, 0, Zone.Hand);

        // Two creatures tap for {c} each, usable for the artifact only.
        Assert.True(ManaPayment.CanPay(game.State, new PlayerId(0), ManaCost.Parse("{2}"), purpose: new ManaPayment.Purpose(Spell: game.State.Object(trinket))));
        Assert.False(CanPayFor(game, creature));
    }

    [Fact]
    public void ALoyaltyAbilitysManaIsOnlyForDragonSpells()
    {
        var game = Started();
        var sarkhan = Put(game, Cards.Named("Sarkhan, Fireblood"), 0);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{R}", 2, 2), 0, Zone.Hand);

        // Sarkhan has two [+1] abilities; the one that adds mana.
        var index = Cards.Named("Sarkhan, Fireblood").Abilities.ToList().FindIndex(a => a is LoyaltyAbility loyalty && MTGRulesIR.Lowering.NodeWalker.Nodes(loyalty.Effect).Any(n => n is AddMana));
        var plus = game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().Single(x => x.Source == sarkhan && x.Index == index);
        game.Take(plus, new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(2, game.P0().RestrictedList.Sum(x => x.Amount));
        Assert.True(CanPayFor(game, dragon, "{2}"));
        Assert.False(CanPayFor(game, bear, "{2}"));
    }
}
