using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred, the bot misplays from harness playtests. The Search bot no longer considers an activation
/// that does nothing (animating a creature land that's already a creature, or one an activation on the stack animates;
/// sacrificing Powder Keg with nothing of the opponent's to destroy), nor a draw that empties its library. It separates
/// Fact or Fiction's cards into piles as even as it can make them, not five against none. And auto-pay doesn't tap a pain
/// land whose damage would be lethal (Cephalid Coliseum at 1 life) when there's other mana.
/// </summary>
public sealed class EngineRoundNineHundredTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Passive : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            YesNo => new DecisionResponse(Yes: false),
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Passive(), new Passive(), 0);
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

    static ActivateAbility Animate(Game game, ObjectId factory) =>
        game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == factory && x.Text.Contains("becomes", StringComparison.OrdinalIgnoreCase));

    // 1. Pointless activations.

    [Fact]
    public void Animating_a_creature_land_is_pointless_once_it_is_a_creature_or_on_the_way()
    {
        var game = Started();
        // (At the beginning of combat: before it, animating is pointless anyway, engine round 938.)
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        var factory = Put(game, Cards.Named("Mishra's Factory"), P0);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var animate = Animate(game, factory);
        Assert.False(Restraint.Pointless(game.State, P0, animate));
        game.Take(animate, P0);
        Assert.Single(game.State.Stack);
        Assert.True(Restraint.Pointless(game.State, P0, Animate(game, factory)));
        Settle(game);
        Assert.True(Restraint.Pointless(game.State, P0, Animate(game, factory)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Powder_keg_is_pointless_with_nothing_of_the_opponents_to_destroy(bool theirBear, bool pointless)
    {
        var game = Started();
        var keg = Put(game, Cards.Named("Powder Keg"), P0);
        game.Emit(new CountersChanged(keg, "fuse", 2));
        // A two-drop of its own doesn't make it worth it; the opponent's does.
        Put(game, Cards.Vanilla("Mine", "{1}{U}", 2, 2), P0);
        if (theirBear)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var sacrifice = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == keg && x.Text.Contains("acrifice", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, sacrifice));
    }

    // 2. Decking itself.

    [Theory]
    [InlineData(3, false)]
    [InlineData(2, true)]
    [InlineData(1, true)]
    public void A_draw_that_empties_the_library_is_held(int library, bool held)
    {
        var game = Started();
        foreach (var id in game.State.Player(P0).Library.Skip(library).ToList())
            game.MoveToZone(id, Zone.Exile);
        Assert.Equal(library, game.State.Player(P0).Library.Count);
        var search = Put(game, Cards.Named("Frantic Search"), P0, Zone.Hand);
        Assert.Equal(held, Restraint.DecksItself(game.State, P0, new CastSpell(search)));
    }

    [Fact]
    public void A_spell_that_draws_nothing_is_never_held_for_decking()
    {
        var game = Started();
        foreach (var id in game.State.Player(P0).Library.ToList())
            game.MoveToZone(id, Zone.Exile);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Hand);
        Assert.False(Restraint.DecksItself(game.State, P0, new CastSpell(bear)));
    }

    // 3. Piles.

    [Fact]
    public void Five_cards_are_split_into_even_piles_not_five_and_none()
    {
        var game = Started();
        var cards = new[] { ("Big", "{6}"), ("Mid", "{3}"), ("Mid2", "{3}"), ("Small", "{1}"), ("Small2", "{1}") }
            .Select(x => Put(game, Cards.Vanilla(x.Item1, x.Item2, 1, 1), P1, Zone.Library)).ToList();
        var asked = new ChooseTargets(P0, "Separate into piles: choose the cards of the first pile", cards.Select(TargetRef.Of).ToImmutableList(), 0, cards.Count);
        var first = HeuristicAgent.FirstPile(game.State, asked).ToList();
        Assert.InRange(first.Count, 1, 4);
        Assert.Contains(TargetRef.Of(cards[0]), first);
        var reply = new HeuristicAgent(0).Decide(game.State, asked);
        Assert.InRange(reply.Targets!.Count, 1, 4);
    }

    // 4. Lethal pain.

    [Fact]
    public void At_one_life_auto_pay_leaves_cephalid_coliseum_untapped()
    {
        var game = Started();
        game.Emit(new LifeChanged(P0, -19, "test"));
        var coliseum = Put(game, Cards.Named("Cephalid Coliseum"), P0);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var spell = Put(game, Cards.Vanilla("Drake", "{1}{U}", 2, 2), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(1, game.State.Player(P0).Life);
        Assert.False(game.State.Object(coliseum).Tapped);
        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
    }

    [Fact]
    public void At_one_life_with_only_the_coliseum_the_spell_isnt_castable()
    {
        var game = Started();
        game.Emit(new LifeChanged(P0, -19, "test"));
        Put(game, Cards.Named("Cephalid Coliseum"), P0);
        var spell = Put(game, Cards.Vanilla("Wisp", "{U}", 1, 1), P0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell);
    }

    [Fact]
    public void With_life_to_spare_the_coliseum_still_pays()
    {
        var game = Started();
        game.Emit(new LifeChanged(P0, -17, "test"));
        Put(game, Cards.Named("Cephalid Coliseum"), P0);
        var spell = Put(game, Cards.Vanilla("Wisp", "{U}", 1, 1), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).Life);
        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
    }
}
