using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-three, from game-auditor reports. The heuristic bot sacrificed Wasteland ("destroy
/// target nonbasic land") with only basics across the table, so it could only target itself: a spell or ability whose
/// target, judged alone, has no permanent worth it (harm with no opponent's permanent, help with none of its own; a
/// permanent its cost sacrifices is gone) isn't cast or activated. The search bot cast Jump Scare on the opponent's
/// creature: a known effect's targets that would only hurt it aren't tried while there's one that wouldn't, and a type
/// added "in addition" reads as help. Sheltered by Ghosts' trigger at a warded creature with no mana for the ward: the
/// fallback already passes over it (round 888's ward check covers triggers); an activated ability's own mana now counts
/// against the ward too, and an effect of unknown kind checks ward as well. Reverent Mantra was cast in a main phase
/// against no creatures, naming black against a red deck: a shield (protection, hexproof, indestructible for creatures)
/// is cast only when something threatens its creatures, and protection from the chosen color names the opponents' most
/// relevant color.
/// </summary>
public sealed class EngineRoundEightHundredNinetyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Aims at the first permanent offered, else the first candidate; says yes; passes.</summary>
    sealed class AtPermanents : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject).Concat(targets.Candidates).Take(Math.Max(targets.Min, 1)).Distinct()),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), first ?? new AtPermanents(), second ?? new AtPermanents(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static ObjectId Put(Game game, string name, PlayerId owner, Zone zone = Zone.Battlefield) => Put(game, Cards.Named(name), owner, zone);

    static CardDefinition Creature(string name, int power, int toughness, Color color = Color.Green) =>
        new(name, ManaCost.Parse("{1}{G}"), [], ["Creature"], ["Bear"], power, toughness, null, [], [], [color]);

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>The heuristic's choice of action for player 0 (lands left out: none is in hand to play anyway).</summary>
    static LegalAction Act(Game game, HeuristicAgent agent = null)
    {
        var options = game.LegalActions(P0).Where(x => x is not PlayLand).ToImmutableList();
        var chosen = (agent ?? new HeuristicAgent(1)).Decide(game.State, new ChooseAction(P0, options));
        return chosen.Index is { } i && i >= 0 && i < options.Count ? options[i] : null;
    }

    static bool Activates(LegalAction action, ObjectId source) => action is ActivateAbility a && a.Source == source;

    static bool Casts(LegalAction action, ObjectId card) => action is CastSpell c && c.Card == card;

    // 1. Wasteland.

    [Fact]
    public void Wasteland_isnt_sacrificed_with_only_basic_lands_across_the_table()
    {
        var game = Started();
        var wasteland = Put(game, "Wasteland", P0);
        Put(game, "Mountain", P1);
        Put(game, Creature("Goblin", 1, 1, Color.Red), P1);
        var ability = (ActivatedAbility)game.State.Object(wasteland).Card.Abilities[1];
        Assert.True(Restraint.SpendsItself(ability));
        Assert.True(Restraint.Wasted(game.State, P0, wasteland, [ability], spendsItself: true));
        for (var seed = 0; seed < 20; seed++)
            Assert.False(Activates(Act(game, new HeuristicAgent(seed, abilityChance: 1)), wasteland));
        // Nor at the opponent's end step, where the report's first one went.
        game.Emit(new StepBegan(Step.End, P1));
        for (var seed = 0; seed < 20; seed++)
            Assert.False(Activates(Act(game, new HeuristicAgent(seed, abilityChance: 1)), wasteland));
    }

    [Fact]
    public void Wasteland_still_destroys_an_opponents_nonbasic_land()
    {
        var game = Started(new HeuristicAgent(1));
        var wasteland = Put(game, "Wasteland", P0);
        var theirs = Put(game, "Wasteland", P1);
        Put(game, Creature("Goblin", 1, 1, Color.Red), P1);
        var ability = (ActivatedAbility)game.State.Object(wasteland).Card.Abilities[1];
        Assert.False(Restraint.Wasted(game.State, P0, wasteland, [ability], spendsItself: true));
        var action = Act(game);
        Assert.True(Activates(action, wasteland));
        game.Take(action, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs)?.Zone ?? Zone.Graveyard);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Wasteland");
    }

    // 2. Jump Scare.

    [Fact]
    public void Jump_scare_reads_as_help_and_so_does_a_type_added_in_addition()
    {
        var game = Started();
        var scare = Put(game, "Jump Scare", P0, Zone.Hand);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(game.State.Object(scare).Card.Abilities[0]).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        var asked = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(bear)], 1, 1, scare, slot);
        Assert.Equal(Intent.Help, TargetIntent.Of(game.State, asked).Intent);

        var target = new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]), Binding: "#1");
        var haunt = new CardDefinition("Haunt", ManaCost.Parse("{W}"), [], ["Instant"], [], null, null, null,
            [new SpellAbility(new Animate(target, Subtypes: ["Horror"], Types: ["Enchantment", "Creature"], InAddition: true))], [], [Color.White]);
        var spell = Put(game, haunt, P0, Zone.Hand);
        Assert.Equal(Intent.Help, TargetIntent.Of(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(bear)], 1, 1, spell, target)).Intent);
    }

    [Fact]
    public void A_pump_with_only_the_opponents_creature_to_aim_at_isnt_cast()
    {
        var game = Started();
        var scare = Put(game, "Jump Scare", P0, Zone.Hand);
        Put(game, Creature("Piggy", 3, 2, Color.Red), P1);
        var spell = game.State.Object(scare).Card.Abilities.OfType<SpellAbility>();
        Assert.True(Restraint.Wasted(game.State, P0, scare, spell));
        Put(game, Creature("Slayer", 2, 2), P0);
        Assert.False(Restraint.Wasted(game.State, P0, scare, spell));
    }

    /// <summary>Plays as the search would, keeping at each of its action choices where the card can be cast the plans that cast it.</summary>
    sealed class Watching(SearchAgent search, Func<ObjectId> card) : IGameDecisionMaker
    {
        public int Asked;
        public readonly List<Plan> Plans = [];
        public DecisionResponse Decide(GameState state, Decision decision) => search.Decide(state, decision);
        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction choose && choose.Options.Any(x => Casts(x, card())))
            {
                Asked++;
                Plans.AddRange(search.Plans(game, choose).Where(p => Casts(choose.Options[p.Action], card())));
            }
            return search.Decide(game, decision);
        }
    }

    static SearchAgent Search() => new(new HeuristicAgent(1), new SearchOptions(Rollouts: 4, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s)));

    [Fact]
    public void The_search_tries_jump_scare_only_on_its_own_creature()
    {
        var scare = default(ObjectId);
        var me = new Watching(Search(), () => scare);
        var game = Started(me, new PassiveAgent());
        Put(game, "Plains", P0);
        scare = Put(game, "Jump Scare", P0, Zone.Hand);
        var slayer = Put(game, Creature("Slayer", 2, 2), P0);
        var piggy = Put(game, Creature("Piggy", 3, 2, Color.Red), P1);
        game.Emit(new LifeChanged(P1, -16, "test"));  // (at 4, the pump could be the game: Restraint.SpendsTrick keeps it for a fight otherwise)
        game.Run(maxTurns: 1);
        Assert.True(me.Asked > 0);
        Assert.NotEmpty(me.Plans);
        Assert.All(me.Plans, x => Assert.DoesNotContain(TargetRef.Of(piggy), x.Targets ?? []));
        Assert.Contains(me.Plans, x => x.Targets is { } targets && targets.Contains(TargetRef.Of(slayer)));
    }

    [Fact]
    public void The_pump_goes_on_its_own_attacker()
    {
        var game = Started();
        var scare = Put(game, "Jump Scare", P0, Zone.Hand);
        var slayer = Put(game, Creature("Slayer", 2, 2), P0);
        var piggy = Put(game, Creature("Piggy", 3, 2, Color.Red), P1);
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(game.State.Object(scare).Card.Abilities[0]).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        var asked = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(piggy), TargetRef.Of(slayer)], 1, 1, scare, slot);
        Assert.Equal(slayer, Assert.Single(new HeuristicAgent(1).Decide(game.State, asked).Targets!).Object);
    }

    // 3. Ward on a trigger's or an ability's target.

    static readonly CardDefinition Rotunda = new("Rotunda", ManaCost.Parse("{1}{W}"), [], ["Enchantment"], [], null, null, null, [], [], [Color.White]);

    /// <summary>Player 0 casts Sheltered by Ghosts on its Bear with <paramref name="plains"/> Plains; player 1 has Lionheart Glimmer (ward {2}) and, if asked, an unwarded enchantment.</summary>
    static (Game Game, ObjectId Glimmer, ObjectId? Rotunda) Sheltered(int plains, bool rotunda)
    {
        var game = Started(new HeuristicAgent(1));
        for (var i = 0; i < plains; i++)
            Put(game, "Plains", P0);
        Put(game, Creature("Bear", 2, 2), P0);
        var glimmer = Put(game, "Lionheart Glimmer", P1);
        ObjectId? room = rotunda ? Put(game, Rotunda, P1) : null;
        var aura = Put(game, "Sheltered by Ghosts", P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == aura), P0);
        Settle(game);
        return (game, glimmer, room);
    }

    [Fact]
    public void Sheltered_by_ghosts_exiles_the_unwarded_permanent_when_the_ward_cant_be_paid()
    {
        var (game, glimmer, rotunda) = Sheltered(plains: 2, rotunda: true);
        Assert.Equal(Zone.Exile, game.State.Object(rotunda.Value)?.Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(glimmer)?.Zone);
    }

    [Fact]
    public void With_mana_for_the_ward_or_no_other_target_the_warded_creature_is_chosen()
    {
        var (paid, glimmer, rotunda) = Sheltered(plains: 4, rotunda: true);
        Assert.Equal(Zone.Exile, paid.State.Object(glimmer)?.Zone);
        Assert.Equal(Zone.Battlefield, paid.State.Object(rotunda.Value)?.Zone);
        // The only target: aimed at anyway (it's a "must"), and countered by the ward.
        var (alone, only, _) = Sheltered(plains: 2, rotunda: false);
        Assert.Equal(Zone.Battlefield, alone.State.Object(only)?.Zone);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void An_activated_abilitys_own_mana_counts_against_the_ward(int lands, bool unaffordable)
    {
        var game = Started();
        for (var i = 0; i < lands; i++)
            Put(game, "Plains", P0);
        var rod = Put(game, "Rod of Ruin", P0);
        var glimmer = Put(game, "Lionheart Glimmer", P1);
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(game.State.Object(rod).Card.Abilities[0]).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        Assert.Equal(unaffordable, Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(glimmer), rod, slot));
        // Without the slot the ability isn't known, and only the lands count.
        Assert.False(Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(glimmer), rod));
    }

    // 4. Reverent Mantra.

    [Fact]
    public void A_shield_isnt_cast_with_nothing_threatening()
    {
        var game = Started();
        for (var i = 0; i < 4; i++)
            Put(game, "Plains", P0);
        Put(game, Creature("Lion", 2, 1, Color.White), P0);
        var mantra = Put(game, "Reverent Mantra", P0, Zone.Hand);
        Put(game, Creature("Paladin", 2, 2, Color.White), P0, Zone.Hand);
        Put(game, "Mountain", P1);
        Assert.True(Restraint.Shields(game.State.Object(mantra).Card));
        Assert.False(Restraint.UnderThreat(game.State, P0));
        for (var seed = 0; seed < 20; seed++)
            Assert.False(Casts(Act(game, new HeuristicAgent(seed, instantChance: 1)), mantra));
        game.Emit(new StepBegan(Step.End, P1));
        for (var seed = 0; seed < 20; seed++)
            Assert.False(Casts(Act(game, new HeuristicAgent(seed, instantChance: 1)), mantra));
    }

    [Fact]
    public void The_search_doesnt_plan_a_shield_with_nothing_threatening()
    {
        var mantra = default(ObjectId);
        var me = new Watching(Search(), () => mantra);
        var game = Started(me, new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, "Plains", P0);
        Put(game, Creature("Lion", 2, 1, Color.White), P0);
        mantra = Put(game, "Reverent Mantra", P0, Zone.Hand);
        Put(game, Creature("Paladin", 2, 2, Color.White), P0, Zone.Hand);
        game.Run(maxTurns: 2);
        Assert.True(me.Asked > 0);
        Assert.Empty(me.Plans);
        Assert.Equal(Zone.Hand, game.State.Object(mantra)?.Zone);
    }

    [Fact]
    public void A_shield_saves_a_creature_from_a_burn_spell_naming_its_color()
    {
        var game = Started(new HeuristicAgent(1));
        for (var i = 0; i < 4; i++)
            Put(game, "Plains", P0);
        var lion = Put(game, Creature("Lion", 2, 1, Color.White), P0);
        var mantra = Put(game, "Reverent Mantra", P0, Zone.Hand);
        // A black permanent of theirs: the burn spell aimed at the lion still decides the color.
        Put(game, new CardDefinition("Idol", ManaCost.Parse("{B}"), [], ["Artifact"], [], null, null, null, [], [], [Color.Black]), P1);
        Put(game, "Mountain", P1);
        var shock = Put(game, "Shock", P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == shock), P1);
        Assert.Contains(TargetRef.Of(lion), game.State.Stack[^1].Targets);
        Assert.True(Restraint.UnderThreat(game.State, P0));
        var action = Act(game);
        Assert.True(Casts(action, mantra));
        game.Take(action, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(lion)?.Zone);
        Assert.Contains(game.Log, e => e is MTGEngine.Core.ChoiceMade { Choice: "Red" });
        Assert.DoesNotContain(game.Log, e => e is MTGEngine.Core.ChoiceMade { Choice: "Black" });
    }
}
