
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFiveTests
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

    // Sweep backlog (r904): "you may … When you do, … deals damage to / tap target creature" (General Traag, Savai Thundermane,
    // Thousand Moons Crackshot, Hypothesizzle) wasn't checked for a target only among the bot's own creatures.
    [Theory]
    [InlineData("General Traag, Heart of Stone", false, true)]
    [InlineData("General Traag, Heart of Stone", true, false)]
    [InlineData("Thousand Moons Crackshot", false, true)]
    [InlineData("Thousand Moons Crackshot", true, false)]
    public void The_bot_declines_a_reflexive_harm_that_could_only_hit_its_own(string name, bool theirs, bool declined)
    {
        var game = Start();
        var source = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        if (theirs)
            Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2, "Wolf"), P1, Zone.Battlefield);
        // Negative case: with a creature of the opponent's to hit, it's worth doing.
        Assert.Equal(declined, MTGEngine.Agents.Heuristics.Restraint.ReflexOnlyAtOwn(game.State, P0, source));
    }

    // Sweep backlog (r948): the Burden of Proof check read "as long as it's an enchantment" (Nyx Infusion) against subtypes
    // only, so an enchantment creature of the bot's never counted and the aura was always aimed at the opponent's creature.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Nyx_Infusion_goes_on_the_bots_own_enchantment_creature(bool enchantmentCreature, int player)
    {
        var game = Start();
        var mine = Put(game, enchantmentCreature ? Cards.Named("Boon Satyr") : Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        var theirs = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2, "Wolf"), P1, Zone.Battlefield);
        var aura = Put(game, Cards.Named("Nyx Infusion"), P0, Zone.Hand);
        var decision = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(mine), TargetRef.Of(theirs)], 1, 1, aura);
        var picked = new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, decision).Targets.Single();
        // Negative case: with no enchantment creature of its own, the -2/-2 goes on the opponent's.
        Assert.Equal(new PlayerId(player), game.State.Object(picked.Object.Value).Controller);
    }

    // Batch 1004: a milled Aetherworks Marvel triggered its own "whenever a permanent you control is put into a graveyard"
    // from the graveyard; a card from the library was never a permanent.
    [Theory]
    [InlineData(Zone.Library, 0)]
    [InlineData(Zone.Battlefield, 1)]
    public void A_permanent_put_into_a_graveyard_comes_from_the_battlefield(Zone from, int energy)
    {
        var game = Start();
        Put(game, Cards.Named("Aetherworks Marvel"), P0, Zone.Battlefield);
        var card = Put(game, Cards.Basic("Plains"), P0, from);
        game.MoveToZone(card, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Negative case: one that leaves the battlefield still counts.
        Assert.Equal(energy, game.State.Player(P0).Energy);
    }

    // Batch 1004: Search cast Fatal Push at a mana value 5 Ishkanah without revolt, where it destroys nothing.
    [Theory]
    [InlineData("{3}{G}{G}", true)]
    [InlineData("{1}{G}", false)]
    public void Fatal_Push_isnt_cast_at_a_creature_it_cant_destroy(string cost, bool wasted)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var push = Put(game, Cards.Named("Fatal Push"), P0, Zone.Hand);
        Put(game, Cards.Vanilla("Beast", cost, 4, 4, "Beast"), P1, Zone.Battlefield);
        // Negative case: one with mana value 2 it destroys.
        Assert.Equal(wasted, MTGEngine.Agents.Heuristics.Restraint.SpellWasted(game.State, P0, new CastSpell(push)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fatal_Push_aims_at_the_creature_it_can_destroy(bool conditionFails)
    {
        var game = Start();
        var push = Put(game, Cards.Named("Fatal Push"), P0, Zone.Hand);
        var big = Put(game, Cards.Vanilla("Beast", conditionFails ? "{4}{G}{G}" : "{G}", 6, 6, "Beast"), P1, Zone.Battlefield);
        var small = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(game.State.Object(push).Card.Abilities[0]).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        var decision = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(big), TargetRef.Of(small)], 1, 1, push, slot);
        var picked = new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, decision).Targets.Single();
        // Negative case: when both can be destroyed, the bigger threat.
        Assert.Equal(conditionFails ? small : big, picked.Object);
    }

    // Batch 1004: Search sacrificed Bloodtithe Harvester with one Blood token for -2/-2 on a 3/3 Enduring Vitality.
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Bloodtithe_Harvester_isnt_sacrificed_for_a_shrink_that_kills_nothing(int toughness, bool pointless)
    {
        var game = Start();
        var harvester = Put(game, Cards.Named("Bloodtithe Harvester"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Blood"), P0);
        Put(game, Cards.Vanilla("Elk", "{2}{G}", 3, toughness, "Elk"), P1, Zone.Battlefield);
        var index = game.State.Object(harvester).Card.Abilities.FindIndex(a => a is ActivatedAbility { Costs: [TapSelf, ..] });
        // Negative case: one it kills is worth the Harvester.
        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, new ActivateAbility(harvester, index, "")));
    }

    // Batch 1004: Tranquil Frillback took {G} three times and then offered no modes ("when you pay this cost one or more
    // times, choose up to that many —").
    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 20)]
    public void Tranquil_Frillback_offers_up_to_as_many_modes_as_times_paid(bool pays, int life)
    {
        var asked = new List<string>();
        var agent = new ScriptedAgent()
            // (Each payment asked, the first answering the "may": round 1036 stopped asking it twice.)
            .Then((s, d) => d is YesNo ? new DecisionResponse(Yes: pays) : null)
            .Then((s, d) => d is YesNo ? new DecisionResponse(Yes: false) : null)
            .Then((s, d) => d is ChooseOne one ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains("gain 4 life", StringComparison.OrdinalIgnoreCase))) : null);
        var game = Start(new Recording(agent, asked));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Tranquil Frillback"), P0, Zone.Battlefield);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Negative case: nothing paid, no mode.
        Assert.Equal(life, game.State.Player(P0).Life);
        // Paid once: one mode, not another.
        Assert.DoesNotContain(asked, x => x == "Choose another mode?");
        Assert.Equal(pays ? 1 : 0, asked.Count(x => x == "Choose a mode"));
    }

    sealed class Recording(IDecisionMaker inner, List<string> asked) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            asked.Add(decision.Prompt);
            return inner.Decide(state, decision);
        }
    }

    // Batch 1004: payment tapped Enduring Vitality's 3/3 for mana (its own "creatures you control have '{t}: add one mana of
    // any color'") with two lands untapped; it lost an attack and a block.
    [Theory]
    [InlineData("{G}", false)]
    [InlineData("{2}", true)]
    public void Payment_taps_a_creature_after_the_lands(string cost, bool creatureTapped)
    {
        var game = Start();
        var vitality = Put(game, Cards.Named("Enduring Vitality"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        var forest = Put(game, Cards.Named("Yavimaya Coast"), P0, Zone.Battlefield);
        Assert.True(game.PayMana(P0, ManaCost.Parse(cost)));
        Assert.True(game.State.Object(forest).Tapped);
        // Negative case: needed, it's tapped too.
        Assert.Equal(creatureTapped, game.State.Object(vitality).Tapped);
    }
}
