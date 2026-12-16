using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-four, from game-auditor reports of bot play. After a mulligan the bot bottomed
/// its only Mountain with a red spell in hand: the land to bottom is now one of a colour in surplus, never the only
/// source of a colour the spells need, and the spells the lands can't pay go before the costliest. The search bot passed
/// its turn with lands in hand: passing stayed a candidate beside a land unless the arena's Prune was on, and the duel
/// server's search had it off; with a land to play, passing is never a candidate now. The search bot cast Fear of
/// Impostors in its own main phase, its "counter target spell" trigger wasted: a flash creature whose enters trigger
/// answers a spell waits for one (or the end of the opponent's turn), and the heuristic keeps its mana open when the
/// turn's other plays fit. The heuristic didn't attack past Goblin Goon, which "can't block unless you control more
/// creatures than attacking player" with the counts tied: conditional "can't block" rules are judged as they stand. And
/// the search bot didn't block a 6/3 with its 2/1 double striker: a double striker's damage counts twice when judging
/// whether a block kills the attacker.
/// </summary>
public sealed class EngineRoundEightHundredNinetyFourTests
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] keywords) =>
        Cards.Vanilla(name, cost, power, toughness) with { Keywords = [.. keywords] };

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Eager(), new Eager(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ChooseTargets BottomOne(Game game, params CardDefinition[] hand)
    {
        var ids = hand.Select(card => Put(game, card, P0, Zone.Hand)).ToList();
        return new ChooseTargets(P0, Game.BottomPrompt, ids.Select(TargetRef.Of).ToImmutableList(), 1, 1);
    }

    static string Bottomed(Game game, ChooseTargets choice) =>
        game.State.Object(Assert.Single(Mulligans.Bottom(game.State, choice)).Object.Value).Card.Name;

    [Fact]
    public void The_only_source_of_a_needed_colour_isnt_bottomed()
    {
        // The audited hand: Hand That Feeds {1}{R}, one Mountain, three Plains and two white four-drops, six to keep.
        var game = Started();
        var choice = BottomOne(game, Cards.Named("Hand That Feeds"), Cards.Basic("Mountain"), Cards.Named("Unsettling Twins"),
            Cards.Basic("Plains"), Cards.Basic("Plains"), Cards.Basic("Plains"), Cards.Named("Lionheart Glimmer"));
        Assert.Equal("Plains", Bottomed(game, choice));
    }

    [Fact]
    public void A_land_of_a_colour_no_spell_needs_is_bottomed_and_lands_still_go_first_in_surplus()
    {
        var game = Started();
        var red = Creature("Red Two", "{1}{R}", 2, 2);
        // Four lands in six is a land too many: the Plains, which no spell needs, goes, though a Mountain is listed first.
        var choice = BottomOne(game, Cards.Basic("Mountain"), red, Cards.Basic("Mountain"), Cards.Basic("Plains"), Cards.Basic("Mountain"), red, red);
        Assert.Equal("Plains", Bottomed(game, choice));
        // All red and too many lands: a Mountain still goes.
        game = Started();
        choice = BottomOne(game, Cards.Basic("Mountain"), red, Cards.Basic("Mountain"), Cards.Basic("Mountain"), Cards.Basic("Mountain"), red, red);
        Assert.Equal("Mountain", Bottomed(game, choice));
    }

    [Fact]
    public void A_spell_the_lands_cant_pay_goes_before_a_costlier_one_they_can()
    {
        var game = Started();
        var choice = BottomOne(game, Cards.Basic("Mountain"), Cards.Basic("Mountain"), Cards.Basic("Mountain"), Cards.Named("Unsettling Twins"),
            Creature("Red Five", "{4}{R}", 5, 5), Creature("Red Two", "{1}{R}", 2, 2), Creature("Red One", "{R}", 1, 1));
        Assert.Equal("Unsettling Twins", Bottomed(game, choice));
        // With a Plains among the lands, the costliest spell goes, as before.
        game = Started();
        choice = BottomOne(game, Cards.Basic("Mountain"), Cards.Basic("Plains"), Cards.Basic("Mountain"), Cards.Named("Unsettling Twins"),
            Creature("Red Five", "{4}{R}", 5, 5), Creature("Red Two", "{1}{R}", 2, 2), Creature("Red One", "{R}", 1, 1));
        Assert.Equal("Red Five", Bottomed(game, choice));
    }

    [Fact]
    public void With_a_land_to_play_passing_isnt_a_search_candidate()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        Put(game, Cards.Basic("Plains"), P0, Zone.Hand);
        Put(game, Creature("Bear", "{1}{W}", 2, 2), P0, Zone.Hand);
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        Assert.Contains(choose.Options, x => x is PassPriority);
        // The duel server's search: no Prune.
        var plans = new SearchAgent(new HeuristicAgent(1), new SearchOptions(Rollouts: 4, Seed: 1, HoldTricks: true, HoldInstants: true)).Plans(game, choose);
        Assert.DoesNotContain(plans, p => choose.Options[p.Action] is PassPriority);
        Assert.Contains(plans, p => choose.Options[p.Action] is PlayLand);
        Assert.Contains(plans, p => choose.Options[p.Action] is CastSpell);
        // Turned off, passing is a candidate again.
        plans = new SearchAgent(new HeuristicAgent(1), new SearchOptions(Rollouts: 4, Seed: 1, LandDrop: false)).Plans(game, choose);
        Assert.Contains(plans, p => choose.Options[p.Action] is PassPriority);
    }

    [Fact]
    public void A_flash_creature_that_counters_a_spell_waits_for_one()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Island"), P0);
        var fear = Put(game, Cards.Named("Fear of Impostors"), P0, Zone.Hand);
        Assert.True(CardRoles.AnswersTheStack(game.State.Object(fear).Card));
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        Assert.Contains(choose.Options, x => x is CastSpell c && c.Card == fear);
        // Not on its own main phase: neither the heuristic nor the search's candidates.
        var picked = new HeuristicAgent(1).Decide(game.State, choose).Index;
        Assert.False(picked is { } i && choose.Options[i] is CastSpell);
        var plans = new SearchAgent(new HeuristicAgent(1), new SearchOptions(Rollouts: 4, Seed: 1)).Plans(game, choose);
        Assert.DoesNotContain(plans, p => choose.Options[p.Action] is CastSpell);

        // In answer to the opponent's spell, it's cast.
        Put(game, Cards.Basic("Mountain"), P1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == bolt), P1);
        Assert.False(game.State.StackIsEmpty);
        choose = new ChooseAction(P0, game.LegalActions(P0));
        picked = new HeuristicAgent(1).Decide(game.State, choose).Index;
        Assert.True(picked is { } j && choose.Options[j] is CastSpell cast && cast.Card == fear);
    }

    [Fact]
    public void A_flash_creature_without_such_a_trigger_is_still_cast_on_its_own_turn()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Island"), P0);
        var flash = Put(game, Creature("Ambusher", "{2}{U}", 3, 2, "Flash"), P0, Zone.Hand);
        Assert.False(CardRoles.AnswersTheStack(game.State.Object(flash).Card));
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        var picked = new HeuristicAgent(1).Decide(game.State, choose).Index;
        Assert.True(picked is { } i && choose.Options[i] is CastSpell cast && cast.Card == flash);
    }

    [Fact]
    public void Mana_is_kept_open_for_the_answer_when_a_smaller_play_fits()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Island"), P0);
        var one = Put(game, Creature("One", "{U}", 1, 1), P0, Zone.Hand);
        Put(game, Creature("Three", "{2}{U}", 3, 3), P0, Zone.Hand);
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        // Without the answer in hand, the costliest spell.
        var picked = new HeuristicAgent(1).Decide(game.State, choose).Index;
        Assert.True(picked is { } i && choose.Options[i] is CastSpell { } big && game.State.Object(big.Card).Card.Name == "Three");
        // With it, the one-drop, leaving three open.
        Put(game, Cards.Named("Fear of Impostors"), P0, Zone.Hand);
        choose = new ChooseAction(P0, game.LegalActions(P0));
        picked = new HeuristicAgent(1).Decide(game.State, choose).Index;
        Assert.True(picked is { } j && choose.Options[j] is CastSpell cast && cast.Card == one);
    }

    /// <summary>The audited board: three 2-power attackers (one a face-down 2/2) against Goblin Matron, Goblin Goon and a tapped Goblin Lackey, the opponent at 10.</summary>
    static (GameState State, ObjectId[] Attackers, ObjectId Goon) GoonBoard(bool extraGoblin)
    {
        var game = Started();
        var believer = Put(game, Cards.Named("True Believer"), P0);
        var lions = Put(game, Cards.Named("Savannah Lions"), P0);
        var angel = Put(game, Cards.Named("Exalted Angel"), P0);
        Put(game, Cards.Named("Goblin Matron"), P1);
        var goon = Put(game, Cards.Named("Goblin Goon"), P1);
        var lackey = Put(game, Cards.Named("Goblin Lackey"), P1);
        if (extraGoblin)
            Put(game, Creature("Goblin Token", "{R}", 1, 1), P1);
        game.Emit(new LifeChanged(P1, -10, "test"));
        var state = game.State.WithObject(game.State.Object(angel) with { FaceDown = true });
        state = state.WithObject(state.Object(lackey) with { Tapped = true });
        return (state, [believer, lions, angel], goon);
    }

    [Fact]
    public void A_creature_that_cant_block_unless_it_has_more_creatures_isnt_counted_as_a_blocker()
    {
        var (state, attackers, goon) = GoonBoard(extraGoblin: false);
        Assert.Equal(2, Characteristics.Of(state, state.Object(attackers[2])).Power);
        Assert.False(CombatPlans.MayBlock(state, state.Object(goon), Characteristics.Of(state, state.Object(goon))));
        var attack = CombatPlans.SensibleAttack(state, P0, attackers);
        // The 2/2s are safe from the 1/1 Matron; the 2/1 Lions isn't.
        Assert.Contains(attackers[0], attack);
        Assert.Contains(attackers[2], attack);
        Assert.DoesNotContain(attackers[1], attack);
        var chosen = new HeuristicAgent(1, extraAttackerChance: 0).Decide(state, new ChooseAttackers(P0, [.. attackers], [new TargetRef(null, P1)])).Objects ?? [];
        Assert.Contains(attackers[0], chosen);
    }

    [Fact]
    public void With_more_creatures_the_goon_blocks_and_nothing_attacks_into_it()
    {
        var (state, attackers, goon) = GoonBoard(extraGoblin: true);
        Assert.True(CombatPlans.MayBlock(state, state.Object(goon), Characteristics.Of(state, state.Object(goon))));
        Assert.Empty(CombatPlans.SensibleAttack(state, P0, attackers));
    }

    static (GameState State, ObjectId Blocker, ObjectId Attacker) Attacked(CardDefinition blocker)
    {
        var game = Started();
        var mine = Put(game, blocker, P0);
        var clown = Put(game, Creature("Clown", "{2}{R}", 6, 3), P1);
        game.Emit(new LifeChanged(P0, -10, "test"));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        var state = game.State.WithObject(game.State.Object(clown) with { Attacking = true });
        return (state, mine, clown);
    }

    [Fact]
    public void A_double_striker_that_kills_the_attacker_blocks()
    {
        var (state, blocker, attacker) = Attacked(Creature("Plaything", "{3}", 2, 1, "DoubleStrike"));
        Assert.Contains((blocker, attacker), CombatPlans.Sensible(state, P0));
        Assert.Contains(CombatPlans.Blocks(state, P0), plan => plan.Contains((blocker, attacker)));
        var blocks = new HeuristicAgent(1).Decide(state, new ChooseBlockers(P0, [(blocker, attacker)])).Blocks;
        Assert.Contains((blocker, attacker), blocks ?? []);
    }

    [Fact]
    public void A_block_that_only_loses_the_blocker_isnt_made()
    {
        var (state, blocker, attacker) = Attacked(Creature("Plain", "{3}", 2, 1));
        Assert.Empty(CombatPlans.Sensible(state, P0));
        var blocks = new HeuristicAgent(1).Decide(state, new ChooseBlockers(P0, [(blocker, attacker)])).Blocks;
        Assert.Empty(blocks ?? []);
    }
}
