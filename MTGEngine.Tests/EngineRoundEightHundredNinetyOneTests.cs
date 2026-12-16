using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-one, from playtest reports. Jump Scare gave its target +2/+2 and nothing else:
/// "until end of turn, target creature gets +2/+2, gains flying, and becomes …" lowered its later clauses with no subject
/// (so they fell back to the spell itself) and no duration (so they'd have lasted the game). Six cards of that shape are
/// overridden (batch 643): each clause acts on the target, until end of turn. The search bot attacked with a 0/2 that
/// could deal no damage, and aimed Clammy Prowler's "another target attacking creature can't be blocked" at that 0/2:
/// creatures that can't deal damage and have no attack trigger aren't attack candidates, and "can't be blocked" is
/// help, worth what the creature hits for (it was read as harm, aimed at the creature it valued least).
/// </summary>
public sealed class EngineRoundEightHundredNinetyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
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

    static CardDefinition Creature(string name, int power, int toughness) =>
        new(name, ManaCost.Parse("{1}{G}"), [], ["Creature"], ["Bear"], power, toughness, null, [], [], [Color.Green]);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Eager(), new Eager(), 0);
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

    static void Cast(Game game, string name, params string[] lands)
    {
        foreach (var land in lands)
            Put(game, Cards.Basic(land), P0);
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static void EndTurn(Game game)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void Jump_scare_gives_its_target_all_three_until_end_of_turn()
    {
        var game = Started();
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Cast(game, "Jump Scare", "Plains");
        var traits = Traits(game, bear);
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.Contains("Enchantment", traits.Types);
        Assert.Contains("Horror", traits.Subtypes);
        Assert.Contains("Bear", traits.Subtypes);
        EndTurn(game);
        traits = Traits(game, bear);
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
        Assert.False(traits.HasKeyword("Flying"));
        Assert.DoesNotContain("Enchantment", traits.Types);
        Assert.DoesNotContain("Horror", traits.Subtypes);
    }

    [Fact]
    public void Dragonshift_ends_with_the_turn_and_the_creature_gets_its_abilities_back()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("White Knight"), P0);
        Assert.True(Traits(game, knight).HasKeyword("First strike"));
        Cast(game, "Dragonshift", "Island", "Mountain", "Island");
        var traits = Traits(game, knight);
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.False(traits.HasKeyword("First strike"));
        EndTurn(game);
        traits = Traits(game, knight);
        Assert.Equal((2, 2), (traits.Power, traits.Toughness));
        Assert.False(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("First strike"));
    }

    [Fact]
    public void Arm_the_cathars_second_and_third_pumps_end_with_the_turn()
    {
        var game = Started();
        var bears = Enumerable.Range(0, 3).Select(i => Put(game, Creature("Bear " + i, 2, 2), P0)).ToList();
        Cast(game, "Arm the Cathars", "Plains", "Plains", "Plains");
        Assert.Equal(2 * 3 + 3 + 2 + 1, bears.Sum(b => Traits(game, b).Power));
        EndTurn(game);
        Assert.All(bears, b => Assert.Equal(2, Traits(game, b).Power));
    }

    [Fact]
    public void A_creature_that_cant_deal_damage_isnt_planned_to_attack()
    {
        var game = Started();
        var wall = Put(game, Creature("Toy", 0, 2), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var plans = CombatPlans.Attacks(game.State, P0);
        Assert.Contains(plans, p => p.Contains(bear));
        Assert.DoesNotContain(plans, p => p.Contains(wall));
        Assert.False(CombatPlans.WorthAttacking(Traits(game, wall)));
        // Nor in the heuristic's own attack, even with no blockers in the way (the playtest's enchanted Grizzly Bears).
        var sensible = CombatPlans.SensibleAttack(game.State, P0, [wall, bear]);
        Assert.Contains(bear, sensible);
        Assert.DoesNotContain(wall, sensible);
        Assert.DoesNotContain(wall, new HeuristicAgent(1, extraAttackerChance: 1).Decide(game.State, new ChooseAttackers(P0, [wall, bear], [new TargetRef(null, P1)])).Objects ?? []);
        // Clammy Prowler's attack trigger is reason enough to attack, whatever its power.
        var prowler = Put(game, Cards.Named("Clammy Prowler"), P0);
        Assert.True(CombatPlans.WorthAttacking(Traits(game, prowler) with { Power = 0 }));
    }

    [Fact]
    public void Cant_be_blocked_goes_on_the_attacker_that_hits_hardest()
    {
        var game = Started();
        var prowler = Put(game, Cards.Named("Clammy Prowler"), P0);
        var toy = Put(game, Creature("Toy", 0, 2), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var state = game.State;
        foreach (var id in new[] { prowler, toy, bear })
            state = state.WithObject(state.Object(id) with { Attacking = true });
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(state.Object(prowler).Card.Abilities[0]).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        var asked = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(toy), TargetRef.Of(bear)], 1, 1, prowler, slot);
        var purpose = MTGEngine.Agents.Heuristics.TargetIntent.Of(state, asked);
        Assert.Equal(MTGEngine.Agents.Heuristics.Intent.Help, purpose.Intent);
        Assert.True(purpose.Evades);
        var chosen = new HeuristicAgent(1).Decide(state, asked);
        Assert.Equal(bear, Assert.Single(chosen.Targets!).Object);
    }

    [Fact]
    public void Other_combat_restrictions_still_harm()
    {
        var slot = new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]), Binding: "#1");
        var effect = new CombatRestriction(slot, ["Block"]);
        var card = new CardDefinition("Restrainer", ManaCost.Parse("{R}"), [], ["Sorcery"], [], null, null, null, [new SpellAbility(effect)], [], [Color.Red]);
        var game = Started();
        var spell = Put(game, card, P0, Zone.Hand);
        var bear = Put(game, Creature("Bear", 2, 2), P1);
        var asked = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(bear)], 1, 1, spell, slot);
        var purpose = MTGEngine.Agents.Heuristics.TargetIntent.Of(game.State, asked);
        Assert.Equal(MTGEngine.Agents.Heuristics.Intent.Harm, purpose.Intent);
        Assert.False(purpose.Evades);
    }
}
