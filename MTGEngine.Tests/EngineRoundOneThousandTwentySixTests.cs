using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentySixTests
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

    // Batch 1026: Mishra's Factory's "{1}: becomes a 2/2 creature" paid with Eldrazi Temple's plain {c} got the Temple's
    // Eldrazi-only restriction, couldn't be paid, and was dropped with the mana lost.
    [Fact]
    public void Eldrazi_temples_plain_mana_animates_mishras_factory()
    {
        var game = Start();
        Put(game, Cards.Named("Eldrazi Temple"), P0, Zone.Battlefield);
        var factory = Put(game, Cards.Named("Mishra's Factory"), P0, Zone.Battlefield);
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == factory && game.State.Object(factory).Card.Abilities[x.Index] is ActivatedAbility { Costs: var costs } && costs.OfType<PayMana>().Any());
        game.Take(animate, P0);
        Settle(game);

        Assert.True(Characteristics.Of(game.State, game.State.Object(factory)).IsCreature);
    }

    // Batch 1026: with Experimental Frenzy out, Search cast a second Experimental Frenzy and Fanatical Firebrand from its hand.
    [Theory]
    [InlineData("Experimental Frenzy")]
    [InlineData("Fanatical Firebrand")]
    public void Experimental_frenzy_stops_casting_from_hand(string name)
    {
        var game = Start();
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var frenzy = Put(game, Cards.Named("Experimental Frenzy"), P0, Zone.Battlefield);
        var held = Put(game, Cards.Named(name), P0, Zone.Hand);
        // Negative case: the opponent's hand isn't locked.
        Put(game, Cards.Basic("Mountain"), P1, Zone.Battlefield);

        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell { Card: var c } && c == held);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        Assert.Contains(game.LegalActions(P1), x => x is CastSpell { Card: var c } && c == bolt);
    }

    // Batch 1026: Search paid {3}{R} twice to destroy the same Experimental Frenzy; the second activation did nothing.
    [Fact]
    public void Bot_doesnt_destroy_its_frenzy_twice()
    {
        var game = Start();
        for (var n = 0; n < 8; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var frenzy = Put(game, Cards.Named("Experimental Frenzy"), P0, Zone.Battlefield);
        var other = Put(game, Cards.Named("Experimental Frenzy"), P0, Zone.Battlefield);
        var first = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == frenzy);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, first));
        game.Take(first, P0);

        Assert.All(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == frenzy), again => Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, again)));
        // Negative case: the other Frenzy's can still be used.
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == other)));
    }

    sealed class Asked(bool pay) : IDecisionMaker
    {
        public List<string> Prompts { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yes)
            {
                Prompts.Add(yes.Prompt);
                return new DecisionResponse(Yes: pay);
            }
            return decision is ChooseTargets targets ? DecisionResponse.Of(targets.Candidates.Take(targets.Min)) : DecisionResponse.Pass;
        }
    }

    // Batch 1026: Thought Lash's cumulative upkeep asked "Exile to prevent: sacrifice?"; the player answered no, meaning not to
    // sacrifice it, and lost it and their library.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cumulative_upkeep_asks_whether_to_pay_it(bool pay)
    {
        var asked = new Asked(pay);
        var game = Start(asked);
        var lash = Put(game, Cards.Named("Thought Lash"), P0, Zone.Battlefield);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        var prompt = Assert.Single(asked.Prompts);
        Assert.StartsWith("Pay Thought Lash's cumulative upkeep (exile the top card of your library)?", prompt);
        Assert.Contains("If you don't, Thought Lash is sacrificed", prompt);
        // Negative case: declining still sacrifices it.
        Assert.Equal(pay ? Zone.Battlefield : Zone.Graveyard, game.State.Object(lash).Zone);
    }
}
