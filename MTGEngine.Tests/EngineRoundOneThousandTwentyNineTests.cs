using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyNineTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    // Open since batch 1024: Search held Wild Ride (a sorcery) as a trick and passed its main phase, though on Slickshot
    // Show-Off, with Leyline of Resonance's copy and Slickshot's own +2, it made the flier's attack exactly lethal at 9.
    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public void Search_casts_the_pump_that_makes_its_attack_lethal(int life, bool lethal)
    {
        var game = Start();
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Slickshot Show-Off"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Leyline of Resonance"), P0, Zone.Battlefield);
        var ride = Put(game, Cards.Named("Wild Ride"), P0, Zone.Hand);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        var cast = options.IndexOf(options.OfType<CastSpell>().First(x => x.Card == ride));

        Assert.Equal(lethal, MTGEngine.Agents.Search.SearchAgent.LethalMainPump(game.State, P0, options).Contains(cast));
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 2, Seed: 1, Parallelism: 1));
        var candidates = search.Candidates(game.State, options);
        Assert.Equal(lethal, candidates.Contains(cast) && !candidates.Any(i => options[i] is PassPriority));
    }

    // Sweep backlog row 4: Galvanic Relay's "during your next turn, you may play that card" was skipped (PlayCard: play duration).
    [Fact]
    public void Galvanic_relay_lets_the_exiled_card_be_played_next_turn()
    {
        var game = Start();
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var relay = Put(game, Cards.Named("Galvanic Relay"), P0, Zone.Hand);
        var top = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Library);
        game.MoveToZone(top, Zone.Library, position: 0);
        var before = game.Log.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == relay), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        Assert.DoesNotContain(game.Log.Skip(before), x => x is EffectSkipped);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell { Card: var c } && c == top);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell { Card: var c } && c == top);
    }

    // Batch 1029: Maelstrom of the Spirit Dragon's "spend this mana only to cast a Dragon spell or an Omen spell" paid for
    // Burst Lightning: the restriction's union of two spell kinds counted as any spell.
    [Fact]
    public void Mana_only_for_dragon_or_omen_spells_doesnt_pay_for_other_spells()
    {
        var game = Start();
        var maelstrom = Put(game, Cards.Named("Maelstrom of the Spirit Dragon"), P0, Zone.Battlefield);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), P0, Zone.Hand);
        var restriction = game.State.Object(maelstrom).Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<ManaRestriction>().Single();

        Assert.False(ManaPayment.Allows(restriction, new ManaPayment.Purpose(game.State.Object(bolt)), game.State, P0, maelstrom));
        Assert.True(ManaPayment.Allows(restriction, new ManaPayment.Purpose(game.State.Object(dragon)), game.State, P0, maelstrom));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell { Card: var c } && c == bolt);
    }
}
