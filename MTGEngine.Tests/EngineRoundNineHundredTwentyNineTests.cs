using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-nine, from harness playtests: Lion's Eye Diamond discarded one card of a hand;
/// Scroll Rack put no cards into the hand; and bot misplays: Rishadan Port tapping a land already tapped, Phyrexian
/// Dreadnought cast (and returned with Shallow Grave) with nothing to sacrifice for it.
/// </summary>
public sealed class EngineRoundNineHundredTwentyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Lions_eye_diamond_paying_for_a_spell_discards_the_rest_of_the_hand()
    {
        var game = Started();
        Put(game, Cards.Named("Lion's Eye Diamond"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{B}", 1, 1), P0, Zone.Hand);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Empty(game.State.Player(P0).Hand);
    }

    [Fact]
    public void Lions_eye_diamond_activated_discards_the_whole_hand()
    {
        var game = Started();
        var diamond = Put(game, Cards.Named("Lion's Eye Diamond"), P0);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Swamp"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == diamond), P0);
        game.ResolveStack();
        Assert.Empty(game.State.Player(P0).Hand);
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Scroll_rack_puts_as_many_cards_from_the_library_into_the_hand_as_it_exiled()
    {
        var game = Started();
        var rack = Put(game, Cards.Named("Scroll Rack"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var held = new[] { Put(game, Cards.Basic("Swamp"), P0, Zone.Hand), Put(game, Cards.Basic("Plains"), P0, Zone.Hand) };
        var library = game.State.Player(P0).Library.Count;
        var tops = game.State.Player(P0).Library.Take(2).ToList();
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == rack), P0);
        game.ResolveStack();
        Assert.Equal(2, game.State.Player(P0).Hand.Count);
        Assert.All(tops, x => Assert.Contains(x, game.State.Player(P0).Hand));
        Assert.Equal(library, game.State.Player(P0).Library.Count);
        Assert.All(held, x => Assert.Contains(x, game.State.Player(P0).Library.Take(2)));
    }

    [Fact]
    public void Rishadan_port_aims_at_an_untapped_land()
    {
        var game = Started();
        var port = Put(game, Cards.Named("Rishadan Port"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var tapped = Put(game, Cards.Basic("Forest"), P1);
        game.Emit(new Tapped(tapped));
        var untapped = Put(game, Cards.Basic("Mountain"), P1);
        var stack = game.State.Stack.Count;
        var candidates = System.Collections.Immutable.ImmutableList.Create(TargetRef.Of(tapped), TargetRef.Of(untapped));
        var slot = Cards.Named("Rishadan Port").Abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Select(a => a.Effect).OfType<MTGRulesIR.Model.Tap>().Single().Objects;
        var ranked = HeuristicAgent.Rank(game.State, new ChooseTargets(P0, "Choose a target", candidates, 1, 1, port, slot));
        Assert.Equal(TargetRef.Of(untapped), ranked[0].Target);
        Assert.True(ranked[1].Score < 0);
        Assert.Equal(stack, game.State.Stack.Count);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void A_dreadnought_without_twelve_power_beside_it_is_cast_for_nothing(int giants, bool nothing)
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, giants))
            Put(game, Cards.Vanilla("Giant", "{4}{R}", 6, 6), P0);
        var dreadnought = Put(game, Cards.Named("Phyrexian Dreadnought"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == dreadnought)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Shallow_grave_returning_a_dreadnought_to_die_is_for_nothing(bool bearOnTop, bool nothing)
    {
        var game = Started();
        Put(game, Cards.Named("Phyrexian Dreadnought"), P0, Zone.Graveyard);
        if (bearOnTop)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Graveyard);
        var grave = Put(game, Cards.Named("Shallow Grave"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == grave)));
    }
}
