using System.Collections.Immutable;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>A learned policy, a second judge and attack lines in the search: each a switch that does what it says, and nothing when it's off.</summary>
public sealed class SearchPolicyTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Likes every plan that casts the named card, by this much.</summary>
    sealed class Likes(string card, double much) : IPolicy
    {
        public (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions) =>
            (0.5, [.. plans.Select(p => actions[p.Action] is CastSpell cast && game.State.Object(cast.Card).Card.Name == card ? 0.5 + much : 0.5)]);

        public double Value(GameState state, PlayerId player) => 0.5;
    }

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card is "Swamp" or "Mountain" ? Cards.Basic(card) : Cards.Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Board(IDecisionMaker first, string land, int lands, params (string Card, PlayerId Owner, Zone Zone)[] cards)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        for (var i = 0; i < lands; i++)
            Put(game, land, P0, Zone.Battlefield);
        foreach (var (card, owner, zone) in cards)
            Put(game, card, owner, zone);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static SearchAgent Bot(int seed, Func<SearchOptions, SearchOptions> with) =>
        new(new HeuristicAgent(seed, restrain: true), with(new SearchOptions(Rollouts: 8, Seed: seed, Parallelism: 1, PriorMargin: 0, RolloutPolicy: s => new HeuristicAgent(s))));

    /// <summary>What it casts first with four Mountains, a Hill Giant and a Raging Goblin in hand.</summary>
    static string FirstCast(Func<SearchOptions, SearchOptions> with, out SearchAgent bot)
    {
        bot = Bot(3, with);
        var game = Board(bot, "Mountain", 4, ("Hill Giant", P0, Zone.Hand), ("Raging Goblin", P0, Zone.Hand));
        var start = game.Log.Count;
        game.PlayTurn(P0);
        return game.Log.Skip(start).OfType<SpellCast>().Select(x => x.Item.Spell is { } spell ? game.State.Object(spell)?.Card.Name : "?").FirstOrDefault();
    }

    [Fact]
    public void A_bot_in_a_seat_that_may_tap_lands_by_hand_leaves_them_to_payment()
    {
        var bot = Bot(3, x => x);
        var game = Board(bot, "Mountain", 4, ("Hill Giant", P0, Zone.Hand));
        game.TapsForManaByHand = [P0];
        var start = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Contains(game.Log.Skip(start), x => x is SpellCast);
        // It tapped and untapped the same land without end.
        Assert.InRange(bot.Stats.Searched, 1, 20);
    }

    [Theory]
    [InlineData("Hill Giant")]
    [InlineData("Raging Goblin")]
    public void A_policy_alone_chooses_without_a_rollout(string card)
    {
        Assert.Equal(card, FirstCast(x => x with { Policy = new Likes(card, 0.3), Rollouts = 0 }, out var bot));
        Assert.Equal(0, bot.Stats.Rollouts);
    }

    [Theory]
    [InlineData("Hill Giant")]
    [InlineData("Raging Goblin")]
    public void A_policys_word_outweighs_the_rollouts_when_it_counts_for_more(string card) =>
        Assert.Equal(card, FirstCast(x => x with { Policy = new Likes(card, 0.5), PolicyWeight = 1000 }, out _));

    [Fact]
    public void A_policy_that_counts_for_nothing_changes_nothing()
    {
        var without = FirstCast(x => x, out _);
        Assert.Equal(without, FirstCast(x => x with { Policy = new Likes("Raging Goblin", 0.5), PolicyWeight = 0 }, out _));
        Assert.Equal(without, FirstCast(x => x with { Policy = new Likes("Hill Giant", 0.5), PolicyWeight = 0 }, out _));
    }

    [Fact]
    public void Plans_cut_by_the_policy_get_no_rollouts()
    {
        Assert.Equal("Raging Goblin", FirstCast(x => x with { Policy = new Likes("Raging Goblin", 0.5), PolicyCut = 0.2 }, out _));
    }

    [Fact]
    public void A_second_judge_that_has_it_backwards_turns_the_choice_round()
    {
        var backwards = BoardEvaluator.Default.With(BoardEvaluator.Default.Weights.ToDictionary(x => x.Key, x => (-x.Value.Mine, -x.Value.Theirs)));
        Assert.Equal(FirstCast(x => x, out var plain), FirstCast(x => x with { Leaf = backwards, LeafWeight = 0 }, out var none));
        Assert.Equal(plain.LastSearch, none.LastSearch);
        FirstCast(x => x with { Leaf = backwards, LeafWeight = 1 }, out var turned);
        Assert.NotEqual(plain.LastSearch, turned.LastSearch);
    }

    /// <summary>Keeps what the plans of the first decision leave behind.</summary>
    sealed class Looks(List<(string Plan, GameState Left)> seen) : IPolicy
    {
        public (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions)
        {
            if (seen.Count == 0)
                seen.AddRange(plans.Select(x => x.Describe(game.State, actions)).Zip(search.CarriedOutOnce(game, player, plans)));
            return (0.5, [.. plans.Select(_ => 0.5)]);
        }

        public double Value(GameState state, PlayerId player) => 0.5;
    }

    // What a policy hears judged is the position with the plan carried out, this turn, and no plan's deal differs from another's; asking changes nothing in the search.
    [Fact]
    public void Each_plan_is_carried_out_once_for_the_judges_a_policy_hears()
    {
        List<(string Plan, GameState Left)> seen = [];
        FirstCast(x => x with { Policy = new Looks(seen), PolicyWeight = 0, PolicyCut = 1 }, out var asked);
        FirstCast(x => x, out var plain);
        Assert.Equal(plain.LastSearch, asked.LastSearch);
        bool There(GameState state, string card) => state.Battlefield.Any(x => x.Card.Name == card);
        var (giant, goblin) = (seen.Single(x => x.Plan.StartsWith("cast Hill Giant")).Left, seen.Single(x => x.Plan.StartsWith("cast Raging Goblin")).Left);
        Assert.True(There(giant, "Hill Giant") && !There(giant, "Raging Goblin"));
        Assert.True(There(goblin, "Raging Goblin") && !There(goblin, "Hill Giant"));
        Assert.Equal(giant.Turn, goblin.Turn);
        Assert.Equal(giant.Player(P1).Library.Select(x => giant.Object(x).Card.Name), goblin.Player(P1).Library.Select(x => goblin.Object(x).Card.Name));
    }

    /// <summary>Keeps the turn and step of each position it's asked to judge.</summary>
    sealed class Notes(List<(int Turn, Step Step)> seen) : IPolicy
    {
        public (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions) =>
            throw new InvalidOperationException("asked for more than its value");

        public double Value(GameState state, PlayerId player)
        {
            seen.Add((state.Turn, state.Step));
            return 0.5;
        }
    }

    // The game is searched in turn 4. A rollout of horizon 2 ends with turn 6; the learned judge is shown the first decision of turn 6, after turn 5.
    [Fact]
    public void The_learned_judge_can_look_earlier_than_the_rollouts_end()
    {
        List<(int Turn, Step Step)> early = [], late = [];
        SearchOptions With(SearchOptions x, List<(int, Step)> seen, int at) => x with { Policy = new Notes(seen), PolicyWeight = 0, ValueWeight = 0.5, Horizon = 2, LeafAt = at };
        FirstCast(x => With(x, late, 0), out _);
        FirstCast(x => With(x, early, 1), out _);
        Assert.All(early, x => Assert.True(x.Step < Step.Main1, x.ToString()));
        Assert.Contains(early, x => x.Turn == 6);
        Assert.All(late, x => Assert.True(x.Step > Step.Main2, x.ToString()));
        Assert.Contains(late, x => x.Turn == 6);
        FirstCast(x => x with { Horizon = 2 }, out var plain);
        FirstCast(x => With(x, [], 1) with { ValueWeight = 0 }, out var nothing);
        Assert.Equal(plain.LastSearch, nothing.LastSearch);
    }

    // The same player on both sides in the strong playouts: the same deals and luck, so the same games.
    [Fact]
    public void A_studys_strong_playouts_are_of_the_same_deals()
    {
        var bot = Bot(3, x => x);
        bot.StudyPlayouts = 6;
        bot.StrongPlayer = s => new HeuristicAgent(s);
        bot.StrongPlayouts = x => [.. x.Plans.Select((_, i) => i == 0 ? 5 : 3)];
        SearchAgent.StudiedDecision first = null;
        var game = Board(new Watch(bot, () => first ??= bot.Studied), "Mountain", 4, ("Hill Giant", P0, Zone.Hand), ("Raging Goblin", P0, Zone.Hand));
        game.PlayTurn(P0);
        Assert.NotNull(first);
        Assert.Equal(first.Plans.Count, first.Kinds.Count);
        Assert.Contains("creature", first.Kinds);
        Assert.Equal(first.Plans.Select((_, i) => i == 0 ? 5 : 3), first.Strong.Select(x => x.Count));
        for (var plan = 0; plan < first.Plans.Count; plan++)
            Assert.Equal(first.Playouts[plan].Take(first.Strong[plan].Count).Select(x => (x.Won, x.Turns, x.Leaf)), first.Strong[plan].Select(x => (x.Won, x.Turns, x.Leaf)));
    }

    /// <summary>The first choice of <see cref="FirstCast"/>'s turn, by a bot that has its close choices played out: what it played them out for, and what it cast.</summary>
    static (string Cast, List<(string Plan, double Mean, double? Strong)> Said, int Deals, bool Changed) PlayedOut(StrongChoice strong, int parallel = 1, bool players = true)
    {
        var bot = Bot(3, x => x with { Strong = strong, Parallelism = parallel });
        if (players)
            bot.StrongPlayer = s => new HeuristicAgent(s);
        (List<(string, double, double?)>, int, bool)? first = null;
        var game = Board(new Watch(bot, () => first ??= bot.LastPlayedOut is { } x ? (x.Plans.Select(p => (p.Plan.ToString(), p.Mean, p.Strong)).ToList(), x.Deals, x.Changed) : null),
            "Mountain", 4, ("Hill Giant", P0, Zone.Hand), ("Raging Goblin", P0, Zone.Hand));
        var start = game.Log.Count;
        game.PlayTurn(P0);
        var cast = game.Log.Skip(start).OfType<SpellCast>().Select(x => x.Item.Spell is { } spell ? game.State.Object(spell)?.Card.Name : "?").FirstOrDefault();
        return (cast, first?.Item1, first?.Item2 ?? 0, first?.Item3 ?? false);
    }

    [Fact]
    public void A_close_choice_played_out_goes_by_the_word_on_where_its_plans_stand()
    {
        var backwards = BoardEvaluator.Default.With(BoardEvaluator.Default.Weights.ToDictionary(x => x.Key, x => (-3 * x.Value.Mine, -3 * x.Value.Theirs)));
        var one = PlayedOut(new(3, Within: 1, Weight: 1000));
        Assert.Equal(3, one.Deals);
        Assert.InRange(one.Said.Count, 2, 3);
        Assert.All(one.Said, x => Assert.InRange(x.Strong.Value, 0, 1));
        // The one chosen by the rollouts comes first: another takes its place only when its word is better.
        Assert.Equal(one.Said.Max(x => x.Strong) > one.Said[0].Strong, one.Changed);
        // The same on many threads; and a second judge that has it backwards has its say.
        var many = PlayedOut(new(3, Within: 1, Weight: 1000), parallel: 4);
        Assert.Equal((one.Cast, one.Deals, one.Changed), (many.Cast, many.Deals, many.Changed));
        Assert.Equal(one.Said, many.Said);
        Assert.NotEqual(one.Said, PlayedOut(new(3, Within: 1, Weight: 1000, Also: backwards)).Said);
    }

    /// <summary>Plays quickly up to a turn and from then on takes a fifth of a second over every decision.</summary>
    sealed class SlowFrom(IDecisionMaker inner, int turn) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (state.Turn >= turn)
                Thread.Sleep(200);
            return inner.Decide(state, decision);
        }
    }

    // Time is up while the second turn is played: the word after the first stands in, and the bot doesn't wait for what is still being played.
    [Fact]
    public void When_time_is_up_a_deal_goes_by_the_word_after_one_turn()
    {
        var strong = new StrongChoice(3, Within: 1, Weight: 1000, Seconds: 3);
        (IReadOnlyList<(Plan Plan, double Mean, double? Strong)> Plans, int Deals, int Early, bool Changed, double Seconds, IReadOnlyList<double> Playouts, IReadOnlyList<double?> Words)? Out(StrongChoice strong, int slowFrom)
        {
            var bot = Bot(3, x => x with { Strong = strong, Parallelism = 9 });
            var from = 0;
            bot.StrongPlayer = s => new SlowFrom(new HeuristicAgent(s), from + slowFrom);
            var first = bot.LastPlayedOut;
            var game = Board(new Watch(bot, () => first ??= bot.LastPlayedOut), "Mountain", 4, ("Hill Giant", P0, Zone.Hand), ("Raging Goblin", P0, Zone.Hand));
            from = game.State.Turn + 1;
            game.PlayTurn(P0);
            return first;
        }
        var cut = Out(strong, 2).Value;
        Assert.Equal((3, 3), (cut.Deals, cut.Early));
        Assert.InRange(cut.Seconds, 2.9, 4.5);
        Assert.All(cut.Words, x => Assert.Null(x));
        // The words are those of playing on for one turn only; in time, the last word counts, and the same as without a limit.
        Assert.Equal(Out(strong with { Turns = 1, Seconds = 0 }, 100).Value.Plans.Select(x => (x.Plan.ToString(), x.Mean, x.Strong)), cut.Plans.Select(x => (x.Plan.ToString(), x.Mean, x.Strong)));
        var (done, free) = (Out(strong with { Seconds = 60 }, 100).Value, Out(strong with { Seconds = 0 }, 100).Value);
        Assert.Equal((3, 0), (done.Deals, done.Early));
        Assert.Equal(free.Plans.Select(x => (x.Plan.ToString(), x.Mean, x.Strong)), done.Plans.Select(x => (x.Plan.ToString(), x.Mean, x.Strong)));
    }

    [Fact]
    public void A_choice_isnt_played_out_without_players_or_when_none_is_close_and_stands_when_time_is_up()
    {
        var plain = FirstCast(x => x, out _);
        Assert.Null(PlayedOut(null).Said);
        Assert.Null(PlayedOut(new(3, Within: 1), players: false).Said);
        Assert.Null(PlayedOut(new(3, Within: 1, Plans: 1)).Said);
        Assert.Equal(plain, PlayedOut(new(3, Within: 1, Weight: 1000), players: false).Cast);
        var late = PlayedOut(new(3, Within: 1, Weight: 1000, Seconds: 1e-7));
        Assert.Equal((plain, 0, false), (late.Cast, late.Deals, late.Changed));
        Assert.All(late.Said, x => Assert.Null(x.Strong));
    }

    sealed class Watch(SearchAgent inner, Action after) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var response = inner.Decide(game, decision);
            after();
            return response;
        }
    }

    /// <summary>At its first main phase's choice of an action, shows the game.</summary>
    sealed class AtMain(Action<Game, ChooseAction> see) : IGameDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        bool _seen;

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (!_seen && decision is ChooseAction { Paying: null } choose && game.State.Step == Step.Main1)
            {
                _seen = true;
                see(game, choose);
            }
            return _rest.Decide(game.State, decision);
        }
    }

    // A 2/2 facing a 3/3: no attack by itself; once Flame Slash has killed the blocker, the attack is a line of that plan.
    [Fact]
    public void Removal_is_judged_with_the_attack_it_opens()
    {
        var asked = false;
        var agent = new AtMain((game, choose) =>
        {
            asked = true;
            var bot = Bot(1, x => x);
            var bear = game.State.Battlefield.Single(x => x.Card.Name == "Grizzly Bears").Id;
            var plans = bot.Plans(game, choose);
            var pass = new Plan(choose.Options.FindIndex(x => x is PassPriority));
            var slash = plans.First(p => choose.Options[p.Action] is CastSpell);
            Assert.DoesNotContain(bot.AttackLines(game, P0, pass), x => x.Attackers?.Contains(bear) == true);
            Assert.Contains(bot.AttackLines(game, P0, slash), x => x.Attackers?.Contains(bear) == true && x.Targets == slash.Targets && x.Action == slash.Action);
        });
        Board(agent, "Mountain", 1, ("Flame Slash", P0, Zone.Hand), ("Grizzly Bears", P0, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield)).PlayTurn(P0);
        Assert.True(asked);
    }
}
