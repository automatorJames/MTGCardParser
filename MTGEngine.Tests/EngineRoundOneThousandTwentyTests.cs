using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyTests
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

    // Open item (batch 997): Galvanic Iteration ("when you next cast an instant or sorcery spell this turn, copy that spell")
    // is wasted when the player has no other instant or sorcery in hand they can afford after casting it.
    [Theory]
    [InlineData(false, 2, true)]
    [InlineData(true, 2, true)]
    [InlineData(true, 3, false)]
    public void Galvanic_iteration_is_wasted_without_an_affordable_follow_up_spell(bool hasBolt, int lands, bool wasted)
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        for (var i = 1; i < lands; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var iteration = Put(game, Cards.Named("Galvanic Iteration"), P0, Zone.Hand);
        if (hasBolt)
            Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);

        var cast = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == iteration);
        Assert.Equal(wasted, Restraint.SpellWasted(game.State, P0, cast));
    }

    // Batch 1020: Sanity Grinding revealed the top 10 cards, milled the opponent, and left the 10 revealed cards on top
    // of the library because Reveal cleared Rest = null before ChangeZone(Rest[AllRevealed]) ran.
    [Fact]
    public void Sanity_grinding_puts_the_revealed_cards_on_the_bottom_of_the_library()
    {
        var game = Start();
        var topTen = game.State.Player(P0).Library.Take(10).ToList();
        var eleventh = game.State.Player(P0).Library[10];
        var grinding = Put(game, Cards.Named("Sanity Grinding"), P0, Zone.Hand);
        var effects = Cards.Named("Sanity Grinding").SpellEffects.ToList();
        var slot = Assert.Single(TargetSlots.Of(effects));

        Interpreter.ExecuteSteps(effects, new EffectContext(game, P0, grinding,
            new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [slot.Selector] = [TargetRef.Of(P1)] }));

        // The 11th card is now on top, and all 10 revealed cards are at the bottom of the library.
        Assert.Equal(eleventh, game.State.Player(P0).Library[0]);
        var bottomTen = game.State.Player(P0).Library.TakeLast(10).ToHashSet();
        Assert.Equal(topTen.ToHashSet(), bottomTen);
    }

    // Batch 1020: Giant Killer (1/2 tapper) attacked into two 1/1 tokens because TapUtility only checked if a single
    // blocker could kill it, not whether multiple blockers could double-block and kill it.
    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void Tap_utility_creature_stays_home_against_lethal_double_block(int tokens, bool attacks)
    {
        var game = Start();
        var killer = Put(game, Cards.Named("Giant Killer // Chop Down"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        for (var i = 0; i < tokens; i++)
            Put(game, Cards.Vanilla("Human", "{1}", 1, 1), P1, Zone.Battlefield);

        var plans = CombatPlans.Attacks(game.State, P0);
        Assert.Equal(attacks, plans.Any(p => p.Contains(killer)));
    }

    // Batch 1020: Search cast Lightning Bolt in response to its own Young Pyromancer still on the stack, forfeiting the
    // Elemental token; Search now lets its own permanent spell resolve before casting non-copy instants.
    [Fact]
    public void Search_lets_own_permanent_spell_resolve_before_casting_lightning_bolt()
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var pyro = Put(game, Cards.Named("Young Pyromancer"), P0, Zone.Stack);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P0, pyro, StackKind.Spell, [], [], Spell: pyro)));
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var actions = game.LegalActions(P0);
        Assert.Contains(actions, a => a is CastSpell c && c.Card == bolt);

        var bot = new SearchAgent(new HeuristicAgent(1), options: new SearchOptions(Rollouts: 4, Seed: 1));
        var chosen = bot.Decide(game.State, new ChooseAction(P0, actions));
        Assert.IsType<PassPriority>(actions[chosen.Index]);
    }

    // Batch 1020: Agonizing Remorse's ChoiceOf prompt showed two identical "ChooseCards" labels instead of naming the zone.
    [Fact]
    public void Agonizing_remorse_choice_options_name_their_zones()
    {
        var choice = Cards.Named("Agonizing Remorse").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ChoiceOf>().Single();
        var labels = choice.Options.Select(Interpreter.Describe).ToList();
        Assert.Equal(["Choose a nonland card from hand", "Choose a card from graveyard"], labels);
    }
}
