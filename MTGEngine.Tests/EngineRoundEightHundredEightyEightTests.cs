using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-eight, from playtest reports on the bot. At 2 life facing three attackers with
/// two creatures able to block, the search bot blocked nothing: every block plan lost, so they scored alike, and the tie
/// went to the first plan tried, no blocks. Now a bot that can survive the attack only tries blocks that keep it alive,
/// and one that can't tries the plans that block the most first, so it goes down blocking all it can. It also cast
/// removal at a warded creature without the mana left for the ward (now such a target is passed over, and a spell with
/// no other isn't tried), cast an instant in its own main phase (now held for combat or the opponent's turn), and played
/// its last card, a land it had no use for (now kept as a bluff).
/// </summary>
public sealed class EngineRoundEightHundredEightyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, string name, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>Player 0 attacking with <paramref name="giants"/> Hill Giants (3/3); player 1 at <paramref name="life"/> with <paramref name="bears"/> Grizzly Bears.</summary>
    static Game Attacked(int giants, int bears, int life)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var attackers = Enumerable.Range(0, giants).Select(_ => Put(game, "Hill Giant", P0)).ToList();
        foreach (var _ in Enumerable.Range(0, bears))
            Put(game, "Grizzly Bears", P1);
        game.Emit(new LifeChanged(P1, life - game.State.Player(P1).Life, "test"));
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        return game;
    }

    [Fact]
    public void Facing_lethal_whatever_it_blocks_the_bot_tries_blocking_with_everything_first()
    {
        var game = Attacked(giants: 3, bears: 2, life: 2);
        var plans = CombatPlans.Blocks(game.State, P1);
        Assert.Equal(2, plans[0].Count);
        Assert.Equal(plans.Max(x => x.Count), plans[0].Count);
    }

    [Fact]
    public void Where_blocking_keeps_it_alive_no_plan_lets_lethal_damage_through()
    {
        // Two giants for 6 against 5 life: one blocked, 3 gets through and it lives; none blocked, it dies.
        var game = Attacked(giants: 2, bears: 1, life: 5);
        var plans = CombatPlans.Blocks(game.State, P1);
        Assert.NotEmpty(plans);
        Assert.All(plans, x => Assert.True(CombatPlans.Through(game.State, P1, x) < 5));
        Assert.DoesNotContain(plans, x => x.Count == 0);
    }

    [Fact]
    public void An_attack_it_survives_anyway_still_leaves_not_blocking_on_the_table()
    {
        var game = Attacked(giants: 2, bears: 1, life: 20);
        Assert.Contains(CombatPlans.Blocks(game.State, P1), x => x.Count == 0);
    }

    [Fact]
    public void Damage_through_counts_the_unblocked_attackers()
    {
        var game = Attacked(giants: 2, bears: 1, life: 20);
        Assert.Equal(6, CombatPlans.Through(game.State, P1, []));
    }

    static Game InMainPhase(params (string Name, PlayerId Owner, Zone Zone)[] cards)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library, P0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var (name, owner, zone) in cards)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
        }
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(4, false)]
    public void A_warded_target_is_out_of_reach_without_the_mana_for_spell_and_ward(int mountains, bool unaffordable)
    {
        var cards = new List<(string, PlayerId, Zone)> { ("Hexbane Tortoise", P1, Zone.Battlefield), ("Scorching Dragonfire", P0, Zone.Hand) };
        cards.AddRange(Enumerable.Repeat(("Mountain", P0, Zone.Battlefield), mountains));
        var game = InMainPhase([.. cards]);
        var glimmer = game.State.Battlefield.Single(x => x.Card.Name == "Hexbane Tortoise");
        var dragonfire = game.State.Player(P0).Hand.Single();
        Assert.Equal(2, Restraint.WardCost(game.State, glimmer));
        Assert.Equal(unaffordable, Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(glimmer.Id), dragonfire));
    }

    [Fact]
    public void An_unwarded_or_own_permanent_is_never_out_of_reach()
    {
        var game = InMainPhase(("Grizzly Bears", P1, Zone.Battlefield), ("Hexbane Tortoise", P0, Zone.Battlefield), ("Scorching Dragonfire", P0, Zone.Hand));
        var dragonfire = game.State.Player(P0).Hand.Single();
        Assert.All(game.State.Battlefield, x => Assert.False(Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(x.Id), dragonfire)));
    }

    [Fact]
    public void A_last_card_thats_a_land_it_doesnt_need_stays_in_hand()
    {
        var game = InMainPhase(("Mountain", P0, Zone.Battlefield), ("Mountain", P0, Zone.Battlefield), ("Mountain", P0, Zone.Battlefield), ("Plains", P0, Zone.Hand));
        Assert.True(Restraint.HoldLastLand(game.State, P0));
    }

    [Fact]
    public void A_land_beside_other_cards_or_needed_for_a_locked_door_is_played()
    {
        var withSpell = InMainPhase(("Mountain", P0, Zone.Battlefield), ("Plains", P0, Zone.Hand), ("Grizzly Bears", P0, Zone.Hand));
        Assert.False(Restraint.HoldLastLand(withSpell.State, P0));
        // Derelict Attic // Widow's Walk with a door locked ({2}{B} or {3}{B}): more mana wanted than three lands make.
        var room = InMainPhase(("Mountain", P0, Zone.Battlefield), ("Mountain", P0, Zone.Battlefield), ("Mountain", P0, Zone.Battlefield), ("Plains", P0, Zone.Hand), ("Derelict Attic // Widow's Walk", P0, Zone.Battlefield));
        var door = room.State.Battlefield.Single(x => x.Card.Name.StartsWith("Derelict"));
        if (Game.LockedDoor(door) is { } locked && locked.ManaCost.ManaValue > 3)
            Assert.False(Restraint.HoldLastLand(room.State, P0));
    }

    [Fact]
    public void Holding_instants_the_search_casts_its_removal_outside_its_main_phases()
    {
        var search = new SearchAgent(new HeuristicAgent(1), new SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1, HoldInstants: true, RolloutPolicy: s => new HeuristicAgent(s)));
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), search, new PassiveAgent(), 0);
        foreach (var (name, owner, zone) in new[] { ("Mountain", P0, Zone.Battlefield), ("Mountain", P0, Zone.Battlefield), ("Scorching Dragonfire", P0, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield) })
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
        }
        game.Run(maxTurns: 2);
        var step = Step.Untap;
        var active = P0;
        foreach (var e in game.Log)
        {
            if (e is StepBegan began)
                (step, active) = (began.Step, began.Player);
            if (e is SpellCast { Item.Controller: var caster } && caster == P0)
                Assert.False(active == P0 && step is Step.Main1 or Step.Main2, $"cast in its own {step}");
        }
        Assert.True(search.Stats.Searched > 0);
    }
}
