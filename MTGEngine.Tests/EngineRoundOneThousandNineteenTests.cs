using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandNineteenTests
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

    // Open item (fef712dacd): paying Anticipate ({1}{U}) with four Islands and one Wastes while holding Warping Wail
    // ({1}{C}) tapped the Wastes for the generic mana because Diversify/Covers didn't count {C} requirements in hand.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Auto_pay_keeps_wastes_untapped_for_colorless_cost_in_hand(bool holdsWarpingWail, bool mayTapWastes)
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var wastes = Put(game, Cards.Named("Wastes"), P0, Zone.Battlefield);
        var anticipate = Put(game, Cards.Named("Anticipate"), P0, Zone.Hand);
        if (holdsWarpingWail)
            Put(game, Cards.Named("Warping Wail"), P0, Zone.Hand);

        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{1}{U}"), purpose: new ManaPayment.Purpose(Spell: game.State.Object(anticipate)));
        Assert.NotNull(plan);
        if (!mayTapWastes)
            Assert.DoesNotContain(plan, x => x.Source.Id == wastes);
        Assert.Equal(2, plan.Count);
    }

    // Open item (6ade113454-t22): Search never activated Nissa, Who Shakes the World's +1 because CardRoles classified
    // it as Role.Trick and SearchAgent.IsTrick pruned it in Main1/Main2 even though loyalty abilities are sorcery-speed.
    [Fact]
    public void Search_considers_nissas_plus_one_in_main_phase()
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var nissa = Put(game, Cards.Named("Nissa, Who Shakes the World"), P0, Zone.Battlefield);
        var actions = game.LegalActions(P0);
        var plusOne = actions.FindIndex(a => a is ActivateAbility act && act.Source == nissa && act.Index == 1);
        Assert.True(plusOne >= 0);

        var bot = new SearchAgent(new HeuristicAgent(1), options: new SearchOptions(Rollouts: 4, Seed: 1));
        var chosen = bot.Decide(game.State, new ChooseAction(P0, actions));
        Assert.Equal(plusOne, chosen.Index);
    }

    // Open item (84a0d178c4): Crimestopper Sprite collected evidence (exiling its graveyard) to put a stun counter on its
    // own creature when the opponent had no creatures to target.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_declines_optional_additional_cost_when_etb_harm_only_hits_own_creatures(bool opponentHasCreature, bool declines)
    {
        var game = Start();
        var sprite = Put(game, Cards.Named("Crimestopper Sprite"), P0, Zone.Stack);
        Put(game, Cards.Vanilla("Own", "{1}", 2, 2), P0, Zone.Battlefield);
        if (opponentHasCreature)
            Put(game, Cards.Vanilla("Foe", "{1}", 2, 2), P1, Zone.Battlefield);

        Assert.Equal(declines, Restraint.ReflexOnlyAtOwn(game.State, P0, sprite));
    }

    // Batch 1019: Madness (702.35a) bypassed the stack trigger and asked to cast directly during CheckStateAndTriggers.
    [Fact]
    public void Madness_puts_a_triggered_ability_onto_the_stack_before_offering_the_cast()
    {
        var game = Start();
        var rootwalla = Put(game, Cards.Named("Basking Rootwalla"), P0, Zone.Hand);
        game.Discard(P0, rootwalla);
        game.CheckStateAndTriggers();

        // Trigger is on the stack and Basking Rootwalla is still in exile until the trigger resolves.
        var trigger = Assert.Single(game.State.Stack, x => x.Kind == StackKind.Triggered);
        Assert.Contains("madness", trigger.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Zone.Exile, game.State.Object(rootwalla).Zone);

        // PassiveAgent declines YesNo -> Basking Rootwalla moves to the graveyard when the trigger resolves.
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(rootwalla).Zone);
    }

    // Batch 1019: Hold for Ransom ("can't attack or block" + granted buyout ability) had Unknown AuraIntent (so Search
    // considered enchanting its own Sky Crier) and was cast on Sakura-Tribe Elder, which sacrifices in response.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Hold_for_ransom_is_harm_and_pruned_when_only_opposing_creature_sacrifices_freely(bool hasBear, bool wasted)
    {
        var game = Start();
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Sakura-Tribe Elder"), P1, Zone.Battlefield);
        if (hasBear)
            Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var ransom = Put(game, Cards.Named("Hold for Ransom"), P0, Zone.Hand);

        Assert.Equal(Intent.Harm, TargetIntent.AuraPurpose(game.State, game.State.Object(ransom), P0).Intent);
        var cast = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == ransom);
        Assert.Equal(wasted, Restraint.SpellWasted(game.State, P0, cast));
    }

    // Batch 1019: Urza's Mine, Urza's Power Plant, Urza's Tower (and Pristine Talisman) weren't recognized by
    // SearchAgent.PaidAutomatically, so Search tapped them on the opponent's BeginCombat for empty mana.
    [Theory]
    [InlineData("Urza's Mine")]
    [InlineData("Urza's Power Plant")]
    [InlineData("Urza's Tower")]
    [InlineData("Pristine Talisman")]
    public void Conditional_and_rider_tap_mana_sources_are_pruned_as_paid_automatically(string cardName)
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        var perm = Put(game, Cards.Named(cardName), P0, Zone.Battlefield);
        var actions = game.LegalActions(P0);
        Assert.Contains(actions, a => a is ActivateAbility act && act.Source == perm);
        var bot = new SearchAgent(new HeuristicAgent(1), options: new SearchOptions(Rollouts: 4, Seed: 1));
        var chosen = bot.Decide(game.State, new ChooseAction(P0, actions));
        Assert.IsType<PassPriority>(actions[chosen.Index]);
    }

    // Batch 1019: Search passed Main1 with a castable Reality Smasher (haste) and cast it in Main2, forfeiting combat.
    [Fact]
    public void Search_casts_haste_creature_in_main1_instead_of_passing_to_main2()
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Named("Wastes"), P0, Zone.Battlefield);
        var smasher = Put(game, Cards.Named("Reality Smasher"), P0, Zone.Hand);
        var actions = game.LegalActions(P0);
        var castIdx = actions.FindIndex(a => a is CastSpell c && c.Card == smasher);
        Assert.True(castIdx >= 0);

        var bot = new SearchAgent(new HeuristicAgent(1), options: new SearchOptions(Rollouts: 4, Seed: 1));
        var chosen = bot.Decide(game.State, new ChooseAction(P0, actions));
        Assert.Equal(castIdx, chosen.Index);
    }
}
