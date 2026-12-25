using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Plays the Search bot got wrong in games against itself with the Duskmourn draft decks: each a state in which it must choose
/// right whatever its seed, and, with the rule switched off, the option it took (or never saw).
/// </summary>
public sealed class BotJudgementTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The duel service's bot, with fewer rollouts.</summary>
    static SearchAgent Bot(int seed, Func<SearchOptions, SearchOptions> with = null)
    {
        var options = new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true);
        return new SearchAgent(new HeuristicAgent(seed, restrain: true), with?.Invoke(options) ?? options);
    }

    /// <summary>A game with empty hands, the first player's third turn, its creatures able to attack.</summary>
    static Game Board(IDecisionMaker first, IDecisionMaker second, string land, int lands, params (string Card, PlayerId Owner, Zone Zone)[] cards)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), second ?? new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var _ in Enumerable.Range(0, lands))
            Put(game, Cards.Basic(land), P0);
        foreach (var (card, owner, zone) in cards)
            Put(game, Named(card), owner, zone);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static ObjectId The(Game game, string name) => game.State.Objects.Values.Single(x => x.Card.Name.StartsWith(name)).Id;

    static List<Plan> PlansAt(Game game, Step step, SearchAgent bot, out ImmutableList<LegalAction> options)
    {
        game.Emit(new StepBegan(step, P0));
        game.Emit(new PriorityGiven(P0));
        options = game.LegalActions(P0);
        return bot.Plans(game, new ChooseAction(P0, options));
    }

    /// <summary>Passes, and at its first choice of the step notes whether the bot would try a spell.</summary>
    sealed class Asks(Step step, SearchAgent bot) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public bool Asked { get; private set; }
        public bool Casts { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && game.State.Step == step && game.State.ActivePlayer == P0 && !Asked)
                (Asked, Casts) = (true, bot.Plans(game, choose).Any(p => choose.Options[p.Action] is CastSpell));
            return _rest.Decide(game.State, decision);
        }
    }

    static List<string> Casts(Game game, int from) => game.Log.Skip(from).OfType<SpellCast>().Where(x => x.Item.Controller == P0).Select(x => game.State.Object(x.Item.Spell.Value)?.Card.Name).ToList();

    // Every subset of three attackers or fewer was read after the loop that numbered them had ended, and was empty.
    [Fact]
    public void Each_subset_of_three_attackers_is_an_attack_to_try()
    {
        var game = Board(null, null, "Forest", 0, ("Grizzly Bears", P0, Zone.Battlefield), ("Hill Giant", P0, Zone.Battlefield), ("Serra Angel", P0, Zone.Battlefield), ("Raging Goblin", P1, Zone.Battlefield));
        Assert.Equal(7, CombatPlans.Attacks(game.State, P0).Count(x => x.Count > 0));
        Assert.Contains(CombatPlans.Attacks(game.State, P0), x => x.SetEquals([The(game, "Grizzly Bears"), The(game, "Hill Giant")]));
        Assert.True(CombatPlans.Attacks(game.State, P0, subsets: false).Count < 7);
    }

    // Two 2/2s stayed home against a board with no creature.
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
    public void With_no_creature_across_the_table_everything_attacks(int seed)
    {
        var game = Board(Bot(seed), null, "Forest", 0, ("Grizzly Bears", P0, Zone.Battlefield), ("Hill Giant", P0, Zone.Battlefield));
        game.PlayTurn(P0);
        Assert.Equal(15, game.State.Player(P1).Life);
    }

    // A face-down 2/2 attacked alone into a full board at 5 life: the attack with everything lost to the swing back, so staying home
    // was the one plan left, and with nothing to weigh the fallback declared the attack, each creature one time in ten.
    [Fact]
    public void The_fallbacks_random_attacker_isnt_the_bots_own()
    {
        int Attacked(bool declare) => Enumerable.Range(1, 20).Count(seed =>
        {
            var game = Board(Bot(seed, x => x with { Declare = declare }), null, "Forest", 0, [.. Enumerable.Repeat(("Grizzly Bears", P0, Zone.Battlefield), 4), .. Enumerable.Repeat(("Grizzly Bears", P1, Zone.Battlefield), 3)]);
            game.Emit(new LifeChanged(P0, -15, "test"));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0);
        });
        Assert.Equal(0, Attacked(true));
        Assert.True(Attacked(false) > 0);
    }

    // A 5/3 took 5 a turn past two 2/2s that together kill it; a 1/1 beside a 4/4 wasn't blocked by a 3/3 for want of a plan with one block.
    [Fact]
    public void Two_blockers_together_and_one_good_block_are_blocks_to_try()
    {
        var game = Board(null, null, "Forest", 0, ("Hill Giant", P1, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield));
        var giant = The(game, "Hill Giant");
        game.Emit(new AttackersDeclared(P1, [giant]));
        Assert.Contains(CombatPlans.Blocks(game.State, P0), x => x.Count(b => b.Attacker == giant) == 2);
        Assert.DoesNotContain(CombatPlans.Blocks(game.State, P0, more: false), x => x.Count(b => b.Attacker == giant) == 2);

        game = Board(null, null, "Forest", 0, ("Grizzly Bears", P1, Zone.Battlefield), ("Raging Goblin", P1, Zone.Battlefield), ("Hill Giant", P0, Zone.Battlefield), ("Craw Wurm", P0, Zone.Battlefield));
        game.Emit(new AttackersDeclared(P1, [The(game, "Grizzly Bears"), The(game, "Raging Goblin")]));
        Assert.Contains(CombatPlans.Blocks(game.State, P0), x => x.Count == 1);
        Assert.DoesNotContain(CombatPlans.Blocks(game.State, P0, more: false), x => x.Count == 1);
    }

    // Chainsaw (3 damage as it enters), Glassworks (4) and Baseball Bat were cast with nothing to hit or to hold them, for in the
    // second main phase passing wasn't a candidate while a permanent could be cast.
    [Theory]
    [InlineData("Glassworks", "Mountain", 1), InlineData("Glassworks", "Mountain", 2), InlineData("Glassworks", "Mountain", 3)]
    [InlineData("Chainsaw", "Mountain", 1), InlineData("Chainsaw", "Mountain", 2), InlineData("Chainsaw", "Mountain", 3)]
    [InlineData("Baseball Bat", "Forest", 1), InlineData("Baseball Bat", "Forest", 2), InlineData("Baseball Bat", "Forest", 3)]
    [InlineData("Trapped in the Screen", "Plains", 1), InlineData("Trapped in the Screen", "Plains", 2), InlineData("Trapped in the Screen", "Plains", 3)]
    public void A_permanent_with_nothing_to_do_as_it_enters_is_kept(string card, string land, int seed)
    {
        var name = card == "Glassworks" ? "Glassworks // Shattered Yard" : card;
        string[] Cast(bool patient)
        {
            var game = Board(Bot(seed, x => x with { Patient = patient }), null, land, 3, (name, P0, Zone.Hand));
            if (land == "Forest")
                Put(game, Cards.Basic("Plains"), P0);
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return [.. Casts(game, start)];
        }
        Assert.Empty(Cast(true));
        Assert.NotEmpty(Cast(false));
    }

    [Fact]
    public void A_permanent_with_a_target_as_it_enters_isnt_idle()
    {
        var game = Board(null, null, "Mountain", 3, ("Chainsaw", P0, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield));
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new CastSpell(The(game, "Chainsaw"))));
        game = Board(null, null, "Mountain", 3, ("Chainsaw", P0, Zone.Hand));
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new CastSpell(The(game, "Chainsaw"))));
    }

    // Seven to nine lands, nothing else to do, and Drowned Diner's door (draw three cards, discard one) stayed locked for three turns.
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
    public void A_rooms_second_door_is_opened_with_the_mana_idle(int seed)
    {
        var game = Board(Bot(seed), null, "Island", 7, ("Meat Locker // Drowned Diner", P0, Zone.Battlefield));
        var room = The(game, "Meat Locker");
        Assert.Contains(Game.LockedDoors(game.State.Object(room)), x => x.Back);
        game.PlayTurn(P0);
        Assert.DoesNotContain(Game.LockedDoors(game.State.Object(room)), x => x.Back);
    }

    /// <summary>Plays a land and passes, and leaves only its second main phase to the bot, noting what the bot weighed first there.</summary>
    sealed class AfterCombat(SearchAgent bot) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public List<string> Weighed { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (game.State.ActivePlayer != P0 || decision is not ChooseAction { Paying: null } choose)
                return _rest.Decide(game.State, decision);
            if (choose.Options.FindIndex(x => x is PlayLand) is var land and >= 0)
                return DecisionResponse.Choose(land);
            if (game.State.Step != Step.Main2)
                return _rest.Decide(game.State, decision);
            var answer = bot.Decide(game, decision);
            Weighed ??= bot.LastSearch.Select(x => x.Plan).ToList();
            return answer;
        }
    }

    // Erratic Apparition was cast after combat at .097 against .396 for passing, which wasn't weighed: the mana of the two
    // counterspells in hand went with it.
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3)]
    public void Keeping_an_instants_mana_is_weighed_after_combat(int seed)
    {
        foreach (var hold in new[] { true, false })
        {
            var agent = new AfterCombat(Bot(seed, x => x with { HoldMana = hold }));
            var game = Board(agent, null, "Island", 2, ("Twist Reality", P0, Zone.Hand), ("Craw Wurm", P1, Zone.Battlefield));
            foreach (var cost in new[] { "{2}{U}", "{1}{U}" })
                Put(game, Cards.Vanilla("Drake" + cost, cost, 2, 2), P0, Zone.Hand);
            game.PlayTurn(P0);
            Assert.Contains(agent.Weighed, x => x.Contains("Drake"));
            Assert.Equal(hold, agent.Weighed.Any(x => x.StartsWith("pass", StringComparison.OrdinalIgnoreCase)));
        }
    }

    // Glimmerlight went from creature to creature seven times in a turn.
    [Fact]
    public void Equipment_moves_once_a_turn_and_not_after_combat()
    {
        foreach (var once in new[] { true, false })
        {
            var game = Board(null, null, "Forest", 5, ("Glimmerlight", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Hill Giant", P0, Zone.Battlefield), ("Craw Wurm", P1, Zone.Battlefield));
            var light = The(game, "Glimmerlight");
            bool Offered(Step step) => PlansAt(game, step, Bot(1, x => x with { EquipOnce = once }), out var options).Any(p => options[p.Action] is ActivateAbility { Source: var source } && source == light);
            Assert.True(Offered(Step.Main1), "not attached yet");
            Assert.True(Offered(Step.Main2), "not attached yet, second main phase");
            game.Emit(new Attached(light, The(game, "Grizzly Bears")));
            Assert.Equal(!once, Offered(Step.Main2));
        }
    }

    /// <summary>At its first choice of the step three bigger creatures come, and it notes which the bot would try an equipment on; else passes.</summary>
    sealed class Equips(Step step) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public List<string> Tried { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (Tried is null && decision is ChooseAction { Paying: null } choose && choose.Player == P0 && game.State.Step == step && game.State.StackIsEmpty)
            {
                foreach (var come in new[] { "Craw Wurm", "Hill Giant", "Patchwork Beastie" })
                    Put(game, Named(come), P0);
                Tried = [.. Bot(1).Plans(game, choose).Where(p => choose.Options[p.Action] is ActivateAbility && p.Targets is not null).Select(p => game.State.Object(p.Targets[0].Object.Value).Card.Name)];
            }
            return _rest.Decide(game.State, decision);
        }
    }

    // Conductive Machete was tried only on two Insects and The Swarmweaver, just come, with three creatures able to attack beside them.
    [Fact]
    public void Equipment_goes_first_to_a_creature_that_can_attack()
    {
        List<string> Tried(Step step)
        {
            var asks = new Equips(step);
            Board(asks, null, "Forest", 5, ("Glimmerlight", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield)).PlayTurn(P0);
            return asks.Tried;
        }
        Assert.Equal(3, Tried(Step.Main1).Count);
        Assert.Equal("Grizzly Bears", Tried(Step.Main1)[0]);
        // After combat, by worth as before.
        Assert.DoesNotContain("Grizzly Bears", Tried(Step.Main2));
    }

    // Winter's Intervention (2 damage) at a 3/3; Stay Hidden, Stay Silent on its own creature with no other.
    [Fact]
    public void Damage_that_kills_nothing_and_a_harmful_aura_for_its_own_arent_candidates()
    {
        bool Tried(string card, string land, bool careful, params (string, PlayerId, Zone)[] cards)
        {
            var asks = new Asks(card.StartsWith("Winter") ? Step.BeginCombat : Step.Main2, Bot(1, x => x with { Careful = careful, Combat = false }));
            var game = Board(asks, null, land, 4, [(card, P0, Zone.Hand), .. cards]);
            game.PlayTurn(P0);
            Assert.True(asks.Asked);
            return asks.Casts;
        }
        Assert.False(Tried("Winter's Intervention", "Swamp", true, ("Hill Giant", P1, Zone.Battlefield)));
        Assert.True(Tried("Winter's Intervention", "Swamp", false, ("Hill Giant", P1, Zone.Battlefield)));
        Assert.True(Tried("Winter's Intervention", "Swamp", true, ("Grizzly Bears", P1, Zone.Battlefield)));
        Assert.False(Tried("Stay Hidden, Stay Silent", "Island", true, ("Hill Giant", P0, Zone.Battlefield)));
        Assert.True(Tried("Stay Hidden, Stay Silent", "Island", true, ("Hill Giant", P0, Zone.Battlefield), ("Craw Wurm", P1, Zone.Battlefield)));
    }

    // Twist Reality, a counterspell or a 2/2, was spent as the 2/2 at the bot's own beginning of combat.
    [Fact]
    public void A_counterspells_other_mode_waits_for_the_opponents_turn()
    {
        foreach (var careful in new[] { true, false })
        {
            var game = Board(null, null, "Island", 3, ("Twist Reality", P0, Zone.Hand));
            var plans = PlansAt(game, Step.BeginCombat, Bot(1, x => x with { Careful = careful }), out var options);
            Assert.Equal(!careful, plans.Any(p => options[p.Action] is CastSpell));
        }
    }

    // Cathartic Parting ("the owner of target artifact or enchantment an opponent controls shuffles it into their library") was
    // read as a help to its target, and Ghostly Dancers' "return an enchantment card from your graveyard" as a bounce of its own
    // permanents: neither was ever cast.
    [Fact]
    public void Cards_misread_as_wasted_are_cast()
    {
        var game = Board(null, null, "Forest", 2, ("Cathartic Parting", P0, Zone.Hand), ("Glimmerlight", P1, Zone.Battlefield));
        Assert.Contains(PlansAt(game, Step.Main1, Bot(1), out var options), p => options[p.Action] is CastSpell);

        game = Board(null, null, "Plains", 5, ("Ghostly Dancers", P0, Zone.Hand));
        Assert.Contains(PlansAt(game, Step.Main1, Bot(1), out options), p => options[p.Action] is CastSpell);
    }

    // The removal was discarded, with land to spare in hand.
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3)]
    public void A_spare_land_is_discarded_before_removal(int seed)
    {
        var game = Board(null, null, "Swamp", 5, ("Murder", P0, Zone.Hand), ("Swamp", P0, Zone.Hand), ("Grizzly Bears", P0, Zone.Hand));
        var hand = game.State.Player(P0).Hand.Select(TargetRef.Of).ToImmutableList();
        string Discarded(int lands, bool wise)
        {
            foreach (var land in game.State.Battlefield.Where(x => x.Controller == P0).Skip(lands).ToList())
                game.MoveToZone(land.Id, Zone.Library, P0);
            var answer = new HeuristicAgent(seed, wiseDiscards: wise).Decide(game.State, new ChooseTargets(P0, "Discard", hand, 1, 1));
            return game.State.Object(answer.Targets[0].Object.Value).Card.Name;
        }
        Assert.Equal("Swamp", Discarded(5, true));
        // With two lands the third is kept, and the removal before a 2/2.
        Assert.Equal("Grizzly Bears", Discarded(2, true));

        // The choice as it was made: Murder or a fifth land.
        game = Board(null, null, "Swamp", 4, ("Murder", P0, Zone.Hand), ("Swamp", P0, Zone.Hand));
        hand = game.State.Player(P0).Hand.Select(TargetRef.Of).ToImmutableList();
        Assert.Equal("Swamp", Discarded(4, true));
        Assert.Equal("Murder", Discarded(4, false));
    }

    // Search divided by zero: a pump that wins now took passing out of the options, and the rule that holds instants in a main
    // phase took out the pump.
    [Fact]
    public void A_pump_that_wins_leaves_something_to_choose()
    {
        foreach (var life in Enumerable.Range(1, 6))
        {
            var game = Board(null, null, "Mountain", 3, ("Turn Inside Out", P0, Zone.Hand), ("Hill Giant", P0, Zone.Battlefield));
            game.Emit(new LifeChanged(P1, life - 20, "test"));
            Assert.NotEmpty(PlansAt(game, Step.Main1, Bot(1), out _));
        }
    }
}
