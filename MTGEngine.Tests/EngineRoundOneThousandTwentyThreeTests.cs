namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyThreeTests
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

    static Game Start()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_once_per_turn_life_payment_can_make_mana_even_while_the_source_is_tapped(bool tapped)
    {
        var game = Start();
        var translator = Put(game, Cards.Named("Kozilek's Translator"), P0, Zone.Battlefield);
        if (tapped)
            game.Emit(new Tapped(translator));

        Assert.True(game.PayMana(P0, ManaCost.Parse("{C}")));
        Assert.Equal(tapped, game.State.Object(translator).Tapped);
        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.False(game.PayMana(P0, ManaCost.Parse("{C}")));
        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Automatic_mana_payment_accounts_for_the_total_life_needed_by_its_sources(int life, bool pays)
    {
        var game = Start();
        Put(game, Cards.Named("Kozilek's Translator"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Kozilek's Translator"), P0, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, life - 20, "test"));

        Assert.Equal(pays, game.PayMana(P0, ManaCost.Parse("{C}{C}")));
        Assert.Equal(pays ? life - 2 : life, game.State.Player(P0).Life);
    }

    // Batch 1023: Lavinia hid both instants even when their mana value was within the caster's land count.
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, true, false)]
    [InlineData(2, true, true)]
    public void Lavinia_bars_only_noncreature_spells_above_the_casters_own_land_count(int lands, bool boltAllowed, bool abradeAllowed)
    {
        var game = Start();
        Put(game, Cards.Named("Lavinia, Azorius Renegade"), P1, Zone.Battlefield);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), P1, Zone.Battlefield);
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var bolt = Put(game, Cards.Named("Flame-Blessed Bolt"), P0, Zone.Hand);
        var abrade = Put(game, Cards.Named("Abrade"), P0, Zone.Hand);
        var creature = Put(game, Cards.Vanilla("Ogre", "{R}{R}", 2, 2), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));

        var casts = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal(boltAllowed, casts.Contains(bolt));
        Assert.Equal(abradeAllowed, casts.Contains(abrade));
        Assert.Contains(creature, casts);
    }
}
