namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-one, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_eldrazi_scion_pays_for_spells(bool scions)
    {
        // Windrider Patrol wasn't offered until the Scion was sacrificed for {C} by hand.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Forest"), P0);
        if (scions)
        {
            Put(game, Cards.Named("Brood Monitor"), P0);
            game.CheckStateAndTriggers();
            game.ResolveStack();
        }
        var tokens = game.State.Battlefield.Count(x => x.IsToken);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == bears);
        Assert.Equal(scions, cast is not null);
        if (!scions)
            return;
        game.Take(cast, P0);
        Assert.Equal(Zone.Stack, game.State.Object(bears).Zone);
        Assert.Equal(tokens - 1, game.State.Battlefield.Count(x => x.IsToken));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ondu_risings_attack_trigger_lasts_the_turn(bool cast)
    {
        // Cast with awaken, then two flyers attacked: no lifelink, no trigger.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Plains"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        if (cast)
        {
            var ondu = Put(game, Cards.Named("Ondu Rising"), P0, Zone.Hand);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ondu), P0);
            game.ResolveStack();
        }
        game.Emit(new AttackersDeclared(P0, [bear], System.Collections.Immutable.ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bear, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(cast, Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Lifelink"));
    }

    [Fact]
    public void A_card_with_no_mana_cost_isnt_cast_from_hand()
    {
        // Search cast Restore Balance from its hand for nothing on turn 3.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Plains"), P0);
        var balance = Put(game, Cards.Named("Restore Balance"), P0, Zone.Hand);
        var offers = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == balance).ToList();
        Assert.DoesNotContain(offers, x => x.Alternative == -1 && !x.Free);
        // Suspending it is still offered.
        Assert.Contains(offers, x => x.Alternative == Game.SuspendCast);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fabricate_makes_servos_when_the_creature_has_left(bool killed)
    {
        // Get Lost on Marionette Master in response: three counters went on the card in the graveyard, no Servos.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var master = Put(game, Cards.Named("Marionette Master"), P0);
        game.CheckStateAndTriggers();
        if (killed)
            game.Destroy(master);
        game.ResolveStack();
        var servos = game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0);
        if (killed)
        {
            Assert.Equal(3, servos);
            Assert.Equal(0, game.State.Object(master)?.CountersOf("+1/+1") ?? 0);
        }
        else
            Assert.True(servos == 3 || game.State.Object(master).CountersOf("+1/+1") == 3);
    }
}
