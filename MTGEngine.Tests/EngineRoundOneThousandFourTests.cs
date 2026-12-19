
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFourTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (the r1002 mana-source probe): a tap-for-mana source with a harmless rider ("you gain 1 life", "put a
    // depletion counter on this land") was never used by payment, so nothing it could pay for was offered.
    [Theory]
    [InlineData("Pristine Talisman", "{2}")]
    [InlineData("Land Cap", "{1}{W}")]
    public void A_mana_source_with_a_harmless_rider_pays(string name, string cost)
    {
        var game = Start();
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var source = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        if (game.State.Object(source).Tapped)
            game.Emit(new Untapped(source));
        var life = game.State.Player(P0).Life;
        // Negative case: one more than the two sources make isn't payable.
        Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{3}")));
        Assert.True(game.PayMana(P0, ManaCost.Parse(cost)));
        Assert.True(game.State.Object(source).Tapped);
        Assert.True(game.State.Player(P0).Life > life || game.State.Object(source).Counters?.GetValueOrDefault("depletion") == 1);
    }

    // Sweep backlog (the r1002 mana-source probe): "add an amount of {g} equal to this creature's power" was never a source.
    [Fact]
    public void A_mana_source_making_its_power_in_mana_pays()
    {
        var game = Start();
        var joiner = Put(game, Cards.Named("Viridian Joiner"), P0, Zone.Battlefield);
        game.Emit(new CountersChanged(joiner, "+1/+1", 2));
        game.Emit(new SummoningSicknessCleared(P0));
        // Negative case: power 3 makes three, not four.
        Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{4}")));
        Assert.True(game.PayMana(P0, ManaCost.Parse("{2}{G}")));
        Assert.True(game.State.Object(joiner).Tapped);
    }

    // Batch 1003: Ghostfire Blade animated by Ensoul Artifact was offered as its own equip's target (301.5c: an Equipment
    // that's also a creature can't equip a creature, and never itself).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_animated_equipment_doesnt_equip_itself_or_stay_on_a_creature(bool animated)
    {
        var game = Start();
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var blade = Put(game, Cards.Named("Ghostfire Blade"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        game.Emit(new Attached(blade, bear));
        if (animated)
            game.Emit(new Attached(Put(game, Cards.Named("Ensoul Artifact"), P0, Zone.Battlefield), blade));
        game.CheckStateAndTriggers();
        // Negative case: an equipment that isn't a creature stays on its creature.
        Assert.Equal(animated ? null : bear, game.State.Object(blade).AttachedTo);
        if (animated)
        {
            game.Emit(new Attached(bear, null));
            game.MoveToZone(bear, Zone.Graveyard);
            Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility a && a.Source == blade);
        }
    }
}
