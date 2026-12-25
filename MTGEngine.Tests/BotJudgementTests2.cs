using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// A second reading of the Search bot's games against itself with the Duskmourn draft decks: what it still got wrong, each a
/// state it must judge right whatever its seed, and, with the rule switched off, wrong again.
/// </summary>
public sealed class BotJudgementTests2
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

    static List<string> Casts(Game game, int from) => game.Log.Skip(from).OfType<SpellCast>().Where(x => x.Item.Controller == P0).Select(x => game.State.Object(x.Item.Spell.Value)?.Card.Name).ToList();

    static int Count(int seeds, Func<int, bool> happens) => Enumerable.Range(1, seeds).AsParallel().WithDegreeOfParallelism(8).Count(happens);

    // Glimmerburst (draw two cards) held in answer to a discard at .003 against .001 and discarded: a fixed margin of .02 decided,
    // which is most of what's left to win or lose there.
    [Fact]
    public void Margins_shrink_as_the_game_is_all_but_decided()
    {
        Assert.Equal(1, SearchAgent.Scale(0.5), 6);
        Assert.Equal(0.36, SearchAgent.Scale(0.9), 6);
        Assert.Equal(0.1, SearchAgent.Scale(0.003), 6);
        int Kept(bool scaled) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { Scaled = scaled }), new HeuristicAgent(seed), "Island", 4, [("Glimmerburst", P0, Zone.Hand), ("Fanatic of the Harrowing", P1, Zone.Hand),
                .. Enumerable.Repeat(("Swamp", P1, Zone.Battlefield), 4), .. Enumerable.Repeat(("Craw Wurm", P1, Zone.Battlefield), 2)]);
            game.Emit(new LifeChanged(P0, -12, "test"));
            var start = game.Log.Count;
            game.Emit(new TurnBegan(4, P1));
            game.PlayTurn(P1);
            return !Casts(game, start).Contains("Glimmerburst");
        });
        Assert.True(Kept(true) < Kept(false), $"{Kept(true)} against {Kept(false)}");
    }

    // Cast by the heuristics alone, at stops no search looks at: Vanish from Sight at its own draw step, a flash 2/1 at its own upkeep.
    [Theory]
    [InlineData("Floodpits Drowner", "Island"), InlineData("Appendage Amalgam", "Swamp")]
    public void No_spell_is_cast_where_nothing_is_searched(string card, string land)
    {
        int Early(bool timely) => Count(60, seed =>
        {
            var game = Board(Bot(seed, x => x with { Timely = timely }), null, land, 4, (card, P0, Zone.Hand), ("Hill Giant", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            var log = game.Log.Skip(start).ToList();
            var cast = log.FindIndex(x => x is SpellCast);
            return cast >= 0 && !log.Take(cast).Any(x => x is StepBegan { Step: Step.Main1 });
        });
        Assert.Equal(0, Early(true));
        Assert.True(Early(false) > 0);
    }

    // Twist Reality's "manifest dread" cast in answer to the bot's own spell, the counterspell gone.
    [Fact]
    public void A_counterspells_other_mode_isnt_an_answer_to_its_own_spell()
    {
        foreach (var timely in new[] { true, false })
        {
            var bot = Bot(1, x => x with { Timely = timely, HoldInstants = false });
            var tried = false;
            var agent = new OverItsOwnSpell((game, choose) => tried |= bot.Plans(game, choose).Any(p => choose.Options[p.Action] is CastSpell));
            var game = Board(agent, null, "Island", 6, ("Twist Reality", P0, Zone.Hand), ("Divination", P0, Zone.Hand));
            game.PlayTurn(P0);
            Assert.True(agent.Asked);
            Assert.Equal(!timely, tried);
        }
    }

    /// <summary>Casts a sorcery, and shows its next choice, with that still on the stack.</summary>
    sealed class OverItsOwnSpell(Action<Game, ChooseAction> see) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public bool Asked { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && game.State.ActivePlayer == P0)
            {
                if (!game.State.StackIsEmpty)
                {
                    Asked = true;
                    see(game, choose);
                }
                else if (choose.Options.FindIndex(x => x is CastSpell cast && game.State.Object(cast.Card).Card.IsSorcery) is var sorcery and >= 0)
                    return DecisionResponse.Choose(sorcery);
            }
            return _rest.Decide(game.State, decision);
        }
    }

    /// <summary>Plays a land and passes, and leaves only its second main phase to the bot, noting what the bot weighed first there.</summary>
    sealed class AfterCombat(SearchAgent bot) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public List<string> Weighed { get; private set; }
        public IReadOnlyList<(string Plan, int Rollouts, double WinChance)> First { get; private set; }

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
            First ??= bot.LastSearch;
            return answer;
        }
    }

    // A second Trapped in the Screen, nothing across the table to exile, tied with Grasping Longneck and was cast: passing, which
    // it had to beat, had been taken out for the Longneck's sake.
    [Fact]
    public void A_permanent_with_nothing_to_do_isnt_cast_beside_one_that_has()
    {
        int Wasted(bool unforced) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { Unforced = unforced }), null, "Plains", 6, ("Trapped in the Screen", P0, Zone.Hand), ("Glimmer Seeker", P0, Zone.Hand));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Casts(game, start).Contains("Trapped in the Screen");
        });
        Assert.Equal(0, Wasted(true));
        // (Nor without Unforced any more: what only removes something is never cast with nothing to remove.)
        Assert.Equal(0, Wasted(false));
    }

    // Unable to Scream on a creature stunned for two turns: in the second main phase it had to go on something.
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3)]
    public void Keeping_an_aura_that_holds_a_creature_down_is_weighed_after_combat(int seed)
    {
        foreach (var unforced in new[] { true, false })
        {
            var agent = new AfterCombat(Bot(seed, x => x with { Unforced = unforced }));
            var game = Board(agent, null, "Island", 1, ("Unable to Scream", P0, Zone.Hand), ("Raging Goblin", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
            game.PlayTurn(P0);
            Assert.Contains(agent.Weighed, x => x.Contains("Scream"));
            Assert.Equal(unforced, agent.Weighed.Any(x => x.StartsWith("pass", StringComparison.OrdinalIgnoreCase)));
        }
    }

    static readonly DeckModel Giants = new([Cards.DeckOf("Giants", (Cards.Basic("Forest"), 17), (Cards.Named("Craw Wurm"), 12), (Cards.Named("Grizzly Bears"), 11))]);

    [Fact]
    public void Removal_spent_on_a_small_creature_costs_what_a_better_target_is_worth()
    {
        double Cost(DeckModel decks, params (string, PlayerId, Zone)[] cards)
        {
            var game = Board(null, null, "Swamp", 4, [("Murder", P0, Zone.Hand), .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 5), .. cards]);
            var target = game.State.Battlefield.First(x => x.Controller == P1 && x.Card.IsCreature && Characteristics.Of(game.State, x).IsCreature);
            return Spending.Cost(game.State, P0, new CastSpell(game.State.Player(P0).Hand[0]), [TargetRef.Of(target.Id)], decks);
        }
        var bears = ("Grizzly Bears", P1, Zone.Battlefield);
        Assert.True(Cost(Giants, bears) > 0.5);
        Assert.Equal(0, Cost(Giants, ("Craw Wurm", P1, Zone.Battlefield)));
        // Less with a second removal spell in hand, and with nothing known of the deck.
        Assert.Equal(Cost(Giants, bears) / 2, Cost(Giants, bears, ("Murder", P0, Zone.Hand)), 6);
        Assert.InRange(Cost(null, bears), 0.1, Cost(Giants, bears));
        // Nothing with death two attacks away.
        Assert.Equal(0, Cost(Giants, [bears, .. Enumerable.Repeat(("Craw Wurm", P1, Zone.Battlefield), 2)]));
    }

    // Murder on a 2/1, Trapped in the Screen on a spent 2/2, Scorching Dragonfire on a 1/1 token.
    [Fact]
    public void Removal_waits_for_a_creature_worth_it()
    {
        int Spent(bool thrift, string target) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { Thrift = thrift, Decks = Giants }), new HeuristicAgent(seed), "Swamp", 4, [("Murder", P0, Zone.Hand), (target, P1, Zone.Battlefield), .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 5)]);
            var start = game.Log.Count;
            game.PlayTurn(P0);
            game.PlayTurn(P1);
            return Casts(game, start).Contains("Murder");
        });
        var (with, without) = (Spent(true, "Grizzly Bears"), Spent(false, "Grizzly Bears"));
        Assert.True(with <= 2 && without > with + 3, $"{with} of 10, {without} without");
        Assert.Equal(10, Spent(true, "Craw Wurm"));
    }

    // Fear of Immobility, a 4/4, attacked past two or three 2/2s turn after turn, 13 life to 5: a pair that both die, or three
    // together, were never tried; nor was a chump block before the attack was lethal.
    [Fact]
    public void A_gang_that_loses_more_than_one_and_a_chump_block_before_it_is_lethal_are_blocks_to_try()
    {
        List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> Blocks(string attacker, int life, bool gangs, params string[] blockers)
        {
            var game = Board(null, null, "Forest", 0, [(attacker, P1, Zone.Battlefield), .. blockers.Select(x => (x, P0, Zone.Battlefield))]);
            game.Emit(new LifeChanged(P0, life - 20, "test"));
            game.Emit(new AttackersDeclared(P1, [The(game, attacker)]));
            return CombatPlans.Blocks(game.State, P0, gangs: gangs);
        }
        Assert.Contains(Blocks("Fear of Immobility", 20, true, "Grizzly Bears", "Grizzly Bears"), x => x.Count == 2);
        Assert.DoesNotContain(Blocks("Fear of Immobility", 20, false, "Grizzly Bears", "Grizzly Bears"), x => x.Count == 2);
        Assert.Contains(Blocks("Craw Wurm", 20, true, "Grizzly Bears", "Grizzly Bears", "Grizzly Bears"), x => x.Count >= 2);
        Assert.Contains(Blocks("Craw Wurm", 9, true, "Grizzly Bears"), x => x.Count == 1);
        Assert.DoesNotContain(Blocks("Craw Wurm", 9, false, "Grizzly Bears"), x => x.Count == 1);
        Assert.DoesNotContain(Blocks("Craw Wurm", 20, true, "Grizzly Bears"), x => x.Count == 1);
    }

    // Rootwise Survivor 3/4 into a 2/3 and a 3/3, Daggermaw Megalodon into the Overlord and its Insects: blocked by two and lost,
    // for the opponent of the rollouts never blocked with two.
    [Fact]
    public void The_opponent_of_its_rollouts_blocks_with_two()
    {
        var game = Board(null, null, "Forest", 0, ("Hill Giant", P1, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield));
        game.Emit(new AttackersDeclared(P1, [The(game, "Hill Giant")]));
        Assert.Equal(2, CombatPlans.Sensible(game.State, P0, pairs: true).Count);
        Assert.Empty(CombatPlans.Sensible(game.State, P0));

        int Attacks(bool pairs) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { RolloutPolicy = s => new HeuristicAgent(s, pairs: pairs), Ganged = false }), null, "Forest", 0,
                ("Rootwise Survivor", P0, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0);
        });
        Assert.True(Attacks(true) <= 1, $"{Attacks(true)} of 10");
        Assert.True(Attacks(false) > 5, $"{Attacks(false)} of 10 without");
    }

    // With eight plans each had two rollouts before half were dropped: Cathartic Parting on a lifelinker went, at .381, for a card drawn at .277.
    [Fact]
    public void Each_of_many_plans_gets_four_rollouts()
    {
        foreach (var fuller in new[] { true, false })
        {
            var bot = Bot(1, x => x with { Rollouts = 24, Fuller = fuller });
            var agent = new AfterCombat(bot);
            var game = Board(agent, null, "Forest", 6, [.. Enumerable.Range(1, 7).Select(i => ("Grizzly Bears", P0, Zone.Graveyard))]);
            foreach (var power in Enumerable.Range(1, 7))
                Put(game, Cards.Vanilla($"Bear{power}", "{1}{G}", power, 2), P0, Zone.Hand);
            game.PlayTurn(P0);
            Assert.Equal(7, agent.First.Count);
            Assert.Equal(fuller ? 4 : 2, agent.First.Min(x => x.Rollouts));
            Assert.InRange(agent.First.Sum(x => x.Rollouts), 24, 52);
        }
    }

    // Glimmerburst, Vanish from Sight and Live or Die cast in the middle of an attack that would win unblocked: any spell "won".
    [Fact]
    public void A_spell_beside_an_attack_that_wins_already_isnt_one_that_wins()
    {
        int Cast(bool already) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { Already = already }), null, "Island", 4, ("Glimmerburst", P0, Zone.Hand), ("Craw Wurm", P0, Zone.Battlefield), ("Craw Wurm", P0, Zone.Battlefield));
            game.Emit(new LifeChanged(P1, -11, "test"));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            var log = game.Log.Skip(start).ToList();
            return log.FindIndex(x => x is SpellCast) is >= 0 and var cast && log.Take(cast).Any(x => x is AttackersDeclared);
        });
        Assert.Equal(0, Cast(true));
        Assert.Equal(10, Cast(false));
    }

    // Fear of Falling's -2/-0 went at a tapped, stunned Spectral Snatcher (ward: discard a card), twice, a card discarded each time.
    [Fact]
    public void A_ward_paid_with_a_card_and_power_taken_from_a_tapped_creature_count_against_a_target()
    {
        var game = Board(null, null, "Island", 6, ("Fear of Falling", P0, Zone.Battlefield), ("Spectral Snatcher", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield), ("Murder", P0, Zone.Hand));
        var (fear, snatcher, bears, murder) = (The(game, "Fear of Falling"), The(game, "Spectral Snatcher"), The(game, "Grizzly Bears"), The(game, "Murder"));
        game.Emit(new Tapped(snatcher));
        TargetRef Best(ObjectId source, bool wards)
        {
            var slot = Characteristics.AbilitiesOf(game.State, game.State.Object(source)).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ObjectSelector>()
                .First(x => x.Quantifier == MTGRulesIR.Model.Quantifier.Target);
            return HeuristicAgent.Rank(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(snatcher), TargetRef.Of(bears)], 1, 1, source, slot), wards)[0].Target;
        }
        Assert.Equal(TargetRef.Of(bears), Best(fear, true));
        Assert.Equal(TargetRef.Of(snatcher), Best(fear, false));
        // Murder, the last card in hand: nothing would be left to pay with.
        Assert.True(Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(snatcher), murder));
        Assert.False(Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(snatcher), murder, cards: false));
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Assert.False(Restraint.WardUnaffordable(game.State, P0, TargetRef.Of(snatcher), murder));
    }

    // The user's report: Vicious Clown cast before Piggy Bank attacked, a land still to play, so that not casting it wasn't weighed; it could do nothing
    // for that attack. What does something for it is still cast first.
    [Theory]
    [InlineData("Vicious Clown", "Mountain", true)]
    [InlineData("Glimmer Seeker", "Plains", true)]
    [InlineData("Glorious Anthem", "Plains", false)]
    [InlineData("Raging Goblin", "Mountain", false)]
    public void A_permanent_that_changes_nothing_for_combat_is_cast_after_it(string card, string land, bool waits)
    {
        (int Before, int After) Cast(bool later)
        {
            int Of(Step step) => Count(12, seed =>
            {
                var game = Board(Bot(seed, x => x with { Later = later, Ganged = later }), new HeuristicAgent(seed), land, 3, (card, P0, Zone.Hand), (land, P0, Zone.Hand), ("Piggy Bank", P0, Zone.Battlefield),
                    ("Flesh Burrower", P1, Zone.Battlefield), ("Oblivious Bookworm", P1, Zone.Battlefield));
                var start = game.Log.Count;
                game.PlayTurn(P0);
                var log = game.Log.Skip(start).ToList();
                return log.FindIndex(x => x is SpellCast) is >= 0 and var cast && log.Take(cast).OfType<StepBegan>().Last().Step == step;
            });
            return (Of(Step.Main1), Of(Step.Main2));
        }
        var (before, after) = Cast(true);
        if (waits)
        {
            Assert.Equal((0, 12), (before, after));
            // (The Clown, on this board, waited by luck; so does the Seeker where the rollouts' players block with two.)
            Assert.True(card == "Vicious Clown" || Cast(false).Before > 0);
        }
        else
            Assert.Equal(Cast(false).Before, before);
    }

    // The user's report: Arabella attacked, and Fear of Surveillance was cast after the combat it would have added to: her X counts creatures with power
    // 2 or less. Casting it first is weighed at least; Glimmer Seeker, a 3/3, still waits.
    [Theory]
    [InlineData("Fear of Surveillance", true)]
    [InlineData("Glimmer Seeker", false)]
    public void What_an_attack_counts_may_come_before_it(string card, bool first)
    {
        var before = Count(12, seed =>
        {
            var game = Board(Bot(seed), new HeuristicAgent(seed), "Plains", 3, (card, P0, Zone.Hand), ("Arabella, Abandoned Doll", P0, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            var log = game.Log.Skip(start).ToList();
            return log.FindIndex(x => x is SpellCast) is >= 0 and var cast && log.Take(cast).OfType<StepBegan>().Last().Step == Step.Main1;
        });
        Assert.Equal(first, before > 0);
    }

    // The user's report: Stalked Researcher, a defender let attack this turn by a room fully unlocked, stayed home from an empty board: no attack with a
    // defender was ever weighed.
    [Fact]
    public void A_defender_let_attack_attacks()
    {
        var game = Board(null, null, "Island", 3, ("Stalked Researcher", P0, Zone.Battlefield));
        var researcher = The(game, "Stalked Researcher");
        bool Weighed() => CombatPlans.Attacks(game.State, P0).Any(x => x.Contains(researcher));
        Assert.False(Weighed());
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(researcher, 0, 0, [], game.State.Turn, Restrictions: ["AttackDespiteDefender"])));
        Assert.True(Weighed());
        Assert.Equal(6, Count(6, seed =>
        {
            var play = Board(Bot(seed), new HeuristicAgent(seed), "Island", 3, ("Stalked Researcher", P0, Zone.Battlefield));
            play.Emit(new TurnBegan(3, P0));
            play.Emit(new SummoningSicknessCleared(P0));
            play.Emit(new TemporaryEffectAdded(new TemporaryEffect(The(play, "Stalked Researcher"), 0, 0, [], null, Restrictions: ["AttackDespiteDefender"])));
            play.PlayTurn(P0);
            return play.State.Player(P1).Life < 20;
        }));
    }

    // The user's report: Meat Locker (tap a creature and put two stun counters on it) went on a 0/2 without abilities, an 11/5 beside it being tapped.
    [Fact]
    public void A_tapped_creature_is_still_worth_stunning()
    {
        var game = Board(null, null, "Island", 3, ("Vicious Clown", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield), ("Meat Locker // Drowned Diner", P0, Zone.Battlefield), ("Baseball Bat", P0, Zone.Battlefield));
        var (clown, bears) = (The(game, "Vicious Clown"), The(game, "Grizzly Bears"));
        game.Emit(new CountersChanged(clown, "+1/+1", 2));
        game.Emit(new Tapped(clown));
        game.Emit(new ChoiceRecorded(The(game, "Meat Locker"), Game.DoorsChoice, "Front"));
        ObjectId? Best(string source)
        {
            var from = The(game, source);
            var slot = game.State.Object(from).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Tap>().Select(x => x.Objects).OfType<MTGRulesIR.Model.ObjectSelector>().First();
            return HeuristicAgent.Rank(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(bears), TargetRef.Of(clown)], 0, 1, from, slot))[0].Target.Object;
        }
        Assert.Equal(clown, Best("Meat Locker"));
        // Tapping alone still passes over what is tapped.
        Assert.Equal(bears, Best("Baseball Bat"));
    }

    // The user's report: Meat Locker locked down Savior of the Small, whose survival returns a creature card on each turn it's tapped.
    [Fact]
    public void A_creature_that_wants_to_be_tapped_is_not_locked_down()
    {
        var game = Board(null, null, "Island", 3, ("Savior of the Small", P1, Zone.Battlefield), ("Arabella, Abandoned Doll", P1, Zone.Battlefield),
            ("Meat Locker // Drowned Diner", P0, Zone.Battlefield), ("Baseball Bat", P0, Zone.Battlefield));
        var (savior, arabella, locker) = (The(game, "Savior of the Small"), The(game, "Arabella"), The(game, "Meat Locker"));
        game.Emit(new ChoiceRecorded(locker, Game.DoorsChoice, "Front"));
        ObjectId? Best(ObjectId source)
        {
            var slot = game.State.Object(source).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Tap>().Select(x => x.Objects).OfType<MTGRulesIR.Model.ObjectSelector>().First();
            return HeuristicAgent.Rank(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(savior), TargetRef.Of(arabella)], 0, 1, source, slot))[0].Target.Object;
        }
        Assert.Equal(arabella, Best(locker));
        // For the turn, as it attacks, tapping is as good against it as against another: it untaps before their second main phase.
        Assert.Equal(savior, Best(The(game, "Baseball Bat")));
    }

    // The user's report: Sheltered by Ghosts went on Wary Watchdog on the third turn, with nothing across the table for it to exile.
    [Fact]
    public void An_aura_that_removes_as_it_arrives_waits_for_something_to_remove()
    {
        Game Third(IDecisionMaker first, params (string, PlayerId, Zone)[] more) =>
            Board(first, new PassiveAgent(), "Plains", 3, [("Sheltered by Ghosts", P0, Zone.Hand), ("Grizzly Bears", P0, Zone.Battlefield), .. more]);
        double Cost(Game game)
        {
            game.Emit(new StepBegan(Step.Main1, P0));
            return Spending.Cost(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().Single(), [], null, dear: true);
        }
        Assert.True(Cost(Third(null)) > 1);
        Assert.Equal(0, Cost(Third(null, ("Hill Giant", P1, Zone.Battlefield))));
        // (With an artifact there it has something to take too.)
        Assert.Equal(0, Cost(Third(null, ("Baseball Bat", P1, Zone.Battlefield))));
    }

    // The user's report: Toby's 4/4 Beast, which can't attack alone, stayed home, for a blocker would have eaten Toby.
    [Fact]
    public void One_that_cannot_attack_alone_takes_another_along()
    {
        var game = Board(null, null, "Plains", 5, ("Toby, Beastie Befriender", P0, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var (toby, beast) = (The(game, "Toby"), game.State.Battlefield.Single(x => x.IsToken).Id);
        game.Emit(new SummoningSicknessCleared(P0));
        var plans = CombatPlans.Attacks(game.State, P0);
        Assert.Contains(plans, x => x.SetEquals([beast, toby]));
        Assert.DoesNotContain(plans, x => x.SetEquals([beast]));
        Assert.True(CombatPlans.TakenAlong(game.State, [toby, beast]));
        Assert.False(CombatPlans.TakenAlong(game.State, [toby]));
        // With nobody to take along there's no attack.
        game.Emit(new Tapped(toby));
        Assert.DoesNotContain(CombatPlans.Attacks(game.State, P0), x => x.Count > 0);
    }

    // The user's report: Search blocked with a Glimmer and a Gremlin and cast Jump Scare on the Glimmer Seeker that had stayed out of the fight.
    [Fact]
    public void A_trick_goes_to_a_creature_in_the_fight()
    {
        var game = Board(null, null, "Plains", 3, ("Jump Scare", P1, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield),
            ("Runeclaw Bear", P0, Zone.Battlefield), ("Raging Goblin", P0, Zone.Battlefield));
        var (trick, bears, giant, bear, goblin) = (The(game, "Jump Scare"), The(game, "Grizzly Bears"), The(game, "Hill Giant"), The(game, "Runeclaw Bear"), The(game, "Raging Goblin"));
        bool Outside(PlayerId me, ObjectId target) => Restraint.OutsideTheFight(game.State, me, trick, TargetRef.Of(target));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bear, goblin]));
        Assert.False(Outside(P1, giant));  // (No blocks yet: whether to keep the trick is SpendsTrick's to say.)
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(bears, bear)]));
        Assert.False(Outside(P1, bears));
        Assert.True(Outside(P1, giant));
        // The attacker's side: the one blocked, not the one that got through, until the damage could win.
        Assert.False(Outside(P0, bear));
        Assert.True(Outside(P0, goblin));
        game.Emit(new LifeChanged(P1, 4 - game.State.Player(P1).Life, "test"));
        Assert.False(Outside(P0, goblin));
    }

    // The user's report: Jump Scare cast on the bot's Fear of Surveillance in the user's main phase, in answer to Growing Dread's trigger: what
    // waits on the stack and threatens none of its creatures is no fight.
    [Theory]
    [InlineData("Divination", "Island", true)]
    [InlineData("Pyroclasm", "Mountain", false)]
    public void A_trick_isnt_cast_in_answer_to_what_threatens_nothing(string theirs, string land, bool kept)
    {
        var asked = 0;
        var answers = new InAnswer((game, choose) =>
        {
            asked++;
            var trick = choose.Options.OfType<CastSpell>().Single(x => game.State.Object(x.Card).Card.Name == "Jump Scare");
            Assert.Equal(kept, Restraint.SpendsTrick(game.State, P1, trick, overOwn: true));
        });
        var game = Board(new OverItsOwnSpell((_, _) => { }), answers, land, 3, (theirs, P0, Zone.Hand), ("Jump Scare", P1, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield),
            ("Plains", P1, Zone.Battlefield), ("Plains", P1, Zone.Battlefield), ("Plains", P1, Zone.Battlefield));
        game.PlayTurn(P0);
        Assert.True(asked > 0);
    }

    /// <summary>Shows its choices while a spell or an ability of the opponent's waits to resolve, and passes.</summary>
    sealed class InAnswer(Action<Game, ChooseAction> see) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && game.State.Stack.Any(x => x.Controller == P0))
                see(game, choose);
            return _rest.Decide(game.State, decision);
        }
    }

    // The user's report: Osseous Sticktwister, a 2/2 with lifelink, attacked into Acrobatic Cheerleader, worth less, and was traded for it. Into a
    // creature that can't kill it, or worth more, it attacks as before.
    [Fact]
    public void A_creature_isnt_offered_for_one_worth_less()
    {
        int Attacks(bool trades, string blocker) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Trades = trades }), new HeuristicAgent(seed), "Swamp", 3, ("Osseous Sticktwister", P0, Zone.Battlefield), (blocker, P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0);
        });
        Assert.Equal(0, Attacks(true, "Acrobatic Cheerleader"));
        Assert.True(Attacks(false, "Acrobatic Cheerleader") > 0);
        Assert.Equal(12, Attacks(true, "Raging Goblin"));
        var board = Board(null, null, "Swamp", 3, ("Osseous Sticktwister", P0, Zone.Battlefield), ("Acrobatic Cheerleader", P1, Zone.Battlefield));
        Assert.True(CombatPlans.OfferedForLess(board.State, P0, The(board, "Osseous")));
        Assert.False(CombatPlans.OfferedForLess(board.State, P1, The(board, "Acrobatic")));
    }
}
