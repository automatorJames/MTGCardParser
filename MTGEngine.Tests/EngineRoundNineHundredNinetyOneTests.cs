
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyOneTests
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

    // Sweep backlog (round 981's pre-blink guard was read only by pumps and "becomes"): a trigger that puts counters on
    // "this creature" finds a new object once it has blinked (rule 400.7).
    [Fact]
    public void A_counter_trigger_from_before_a_blink_misses_the_returned_creature()
    {
        static int Counters(bool blink)
        {
            var game = Start();
            var squire = Put(game, Cards.Named("Skyknight Squire"), P0, Zone.Battlefield);
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
            game.CheckStateAndTriggers();
            Assert.Contains(game.State.Stack, s => s.Source == squire);
            if (blink)
            {
                game.MoveToZone(squire, Zone.Exile);
                game.MoveToZone(squire, Zone.Battlefield);
            }
            game.ResolveStack();
            return game.State.Object(squire).Counters?.GetValueOrDefault("+1/+1") ?? 0;
        }
        Assert.Equal(0, Counters(blink: true));
        // Negative case: with no blink, the counter goes on it.
        Assert.Equal(1, Counters(blink: false));
    }

    [Fact]
    public void Scrapshooters_promised_gift_draws_the_opponent_a_card()
    {
        static int OpponentDraws(bool promise)
        {
            var agent = new ScriptedAgent().Then((_, d) => d is YesNo y && y.Prompt.Contains("gift") ? new DecisionResponse(Yes: promise) : null);
            var game = Start(agent);
            Put(game, Cards.Basic("Forest"), P1, Zone.Library);
            var shooter = Put(game, Cards.Named("Scrapshooter"), P0, Zone.Hand);
            game.Emit(new ManaAdded(P0, Color.Green, 3));
            game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == shooter), P0);
            game.ResolveStack();
            Assert.Equal(Zone.Battlefield, game.State.Object(shooter).Zone);
            return game.State.Player(P1).Hand.Count;
        }
        Assert.Equal(1, OpponentDraws(promise: true));
        // Negative case: no gift promised, no card.
        Assert.Equal(0, OpponentDraws(promise: false));
    }

    // Batch 990: the second sentence of a token's quoted ability lowered outside the token (Rite of Belzenlok, Rekindling Phoenix).
    [Fact]
    public void Rite_of_Belzenloks_Demon_deals_6_damage_when_nothing_else_can_be_sacrificed()
    {
        static int LifeAfterUpkeep(bool fodder)
        {
            var game = Start();
            var rite = Put(game, Cards.Named("Rite of Belzenlok"), P0, Zone.Battlefield);
            game.CheckStateAndTriggers();
            game.ResolveStack();
            game.Emit(new CountersChanged(rite, "lore", 2, P0));
            game.CheckStateAndTriggers();
            game.ResolveStack();
            Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Demon"));
            foreach (var other in game.State.Battlefield.Where(x => x.IsToken && !x.Card.Subtypes.Contains("Demon")).Select(x => x.Id).ToList())
                game.MoveToZone(other, Zone.Graveyard);
            if (fodder)
                Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
            var life = game.State.Player(P0).Life;
            game.Emit(new TurnBegan(3, P0));
            game.Emit(new StepBegan(Step.Upkeep, P0));
            game.CheckStateAndTriggers();
            game.ResolveStack();
            return life - game.State.Player(P0).Life;
        }
        Assert.Equal(6, LifeAfterUpkeep(fodder: false));
        // Negative case: with a creature to sacrifice, no damage.
        Assert.Equal(0, LifeAfterUpkeep(fodder: true));
    }
}
