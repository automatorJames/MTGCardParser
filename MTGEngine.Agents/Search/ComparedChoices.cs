using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// What an agent's settings are worth, choice by choice (<c>arena … compare=FILE a=search b=search,dear=0,open=0</c>): <c>a</c> plays both seats of ordinary
/// games, and at every choice the player <c>b</c> would be is asked as well, with the same seed. A match says whether a dozen settings together win
/// games, and needs thousands to see a point or two; most games hold no choice that they change at all. Here only those choices are played on.
/// <para>
/// Where the two answer otherwise, each is asked again with <c>votes</c> (8) seeds. If they mostly choose the same it was luck (a setting that moves every
/// estimate a hair turns the close ones over), and only how often each chose what is kept. If not, the difference lasts: both plays are played on
/// <c>strong</c> (40) times on the same deals by the search bot on both sides (<c>strongbot=search,rollouts=8,…</c>), for <c>strongturns</c> (15) more turns at the most, what isn't over
/// then counted as the evaluation has it. (Players that don't search waste what is held for later, and call every wait a loss.) Which setting makes the difference is found by turning halves of them off.
/// </para>
/// <para>
/// Most of the time goes into playing on. With <c>share=0.3</c> only so many of the lasting differences are, picked by lot from the game's number and the choice's, and each
/// counts for as many as weren't: many games told in part say more than few told whole, as a game's worth is the sum of a handful of choices.
/// </para>
/// <para>
/// Choices on the way of a play (what to discard, find, put back or target) are judged too: the game is taken up again from the last time a player
/// was asked for an action, answered as it was up to there, and then with either answer; what is hidden is dealt anew only from the next action on.
/// </para>
/// </summary>
public sealed class ComparedChoices(ComparedChoices.Setup setup, ComparedChoices.Thread thread, SearchAgent a, ComparedChoices.Bot b, int game, string deck, string against) : IGameDecisionMaker
{
    /// <summary>The two players from a seed, <paramref name="Less"/> the first with some of the settings as the second has them, and the judge's.</summary>
    /// <param name="Each">The settings are each asked after by themselves, and all that make the difference alone are named (none: it takes more than one of them, or something else).</param>
    /// <param name="Others">More judges, each playing on from the same choices.</param>
    /// <param name="Near">Only where a player faces a lethal attack (<see cref="NearLethal"/>).</param>
    public sealed record Setup(Func<int, SearchAgent> A, Func<int, Bot> B, Func<IReadOnlyList<string>, int, Bot> Less, Func<int, IDecisionMaker> Strong, IReadOnlyList<string> Settings, int Votes, int Deals, int Turns, double Share = 1, bool Each = false,
        IReadOnlyList<Func<int, IDecisionMaker>> Others = null, bool Near = false);

    /// <summary>A bot that is asked: one of this build, or of another, of which only what the engine has crosses over.</summary>
    /// <param name="Count">Tells it how many choices came before this one, for its deals follow from that.</param>
    /// <param name="Behind">The plan behind its last answer.</param>
    public sealed record Bot(IGameDecisionMaker Agent, Action<int> Count, Func<Plan> Behind)
    {
        public static implicit operator Bot(SearchAgent x) => new(x, n => x.Stats.Decisions = n, () => x.LastPlan);
    }

    /// <summary>What both seats of a game share: where a player was last asked for an action, and every answer since.</summary>
    public sealed class Thread
    {
        public Game From;
        public readonly List<DecisionResponse> Answers = [];
        public readonly List<string> Lines = [];
    }

    /// <summary>A choice the two answered otherwise.</summary>
    /// <param name="Kind">"action", or what else was asked ("Discard").</param>
    /// <param name="Shares">How often a chose <paramref name="Mine"/> and <paramref name="Theirs"/>, and how often b did, of the seeds asked.</param>
    /// <param name="By">The settings that make the difference: one, or several that do so only together.</param>
    /// <param name="Points">How far a's answer is ahead, in points of win chance, with its standard error; null where it couldn't be played on (<paramref name="Why"/>).</param>
    /// <param name="Sign">-1 where the two answered the other way about this time: over many games, what a choice that is played so now and then adds is counted as often as it is.</param>
    /// <param name="Chance">That a lasting difference is played on at all (<c>share</c>); one that is counts for those that aren't, 1 over this times.</param>
    /// <param name="Seconds">Of one thread's work or so: asking again, finding the setting, playing on.</param>
    /// <param name="Others">The same by each of the other judges: points, standard error.</param>
    /// <param name="Near">See <see cref="NearLethal"/>.</param>
    public sealed record Difference(int Game, int Seat, string Deck, string Against, int Choice, int Turn, string Step, bool OwnTurn, string Kind, string Mine, string Theirs, double[] Shares, bool Lasts,
        string[] By = null, int Deals = 0, double? Points = null, double Error = 0, string Why = null, double[] Seconds = null, int Sign = 1, double Chance = 1, double[][] Others = null, bool Near = false, string Board = null);

    /// <summary>A game's end: that it was compared to the end, and what that took.</summary>
    public sealed record Finished(int Done, string[] Decks, int Choices, int Turns, string Error, double Seconds, int Near = 0);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    bool _apart;
    public int Choices { get; private set; }

    /// <summary>How many of the choices were <see cref="NearLethal"/>.</summary>
    public int Near { get; private set; }

    /// <summary>Whether the creatures of a player, all attacking, are lethal to the other before blocks: in the combat now, or in the player's next one.</summary>
    public static bool NearLethal(GameState state) => state.Players.Any(p => state.Battlefield.Where(x => x.Controller != p.Id).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
        .Where(x => x.Traits.IsCreature && (x.Object.Attacking || CombatPlans.CanAttack(state, x.Object, x.Traits, later: true))).Sum(x => (long)CombatPlans.Dealt(x.Traits)) >= p.Life);

    public DecisionResponse Decide(GameState state, Decision decision) => a.Decide(state, decision);

    public DecisionResponse Decide(Game now, Decision decision)
    {
        var state = now.State;
        var action = decision as ChooseAction;
        if (action is { Paying: null })
        {
            thread.From = now.Copy([Nobody.Instance, Nobody.Instance]);
            thread.Answers.Clear();
        }
        var near = NearLethal(state);
        if (near)
            Near++;
        if (setup.Near && (!near || action is null && _apart))
        {
            // (Not asked about the action, b has no plan to answer by on the way.)
            _apart |= action is null or { Paying: null };
            var alone = a.Decide(now, decision);
            Choices++;
            thread.Answers.Add(alone);
            return alone;
        }
        b.Count(a.Stats.Decisions);
        var (mine, theirs) = (a.Decide(now, decision), b.Agent.Decide(now, decision));
        Choices++;
        if (action is { Paying: not null })
        {
            thread.Answers.Add(mine);
            return mine;
        }
        // (After an action the two chose otherwise, b answers for a play that wasn't made: not asked till the next.)
        if (action is not null || !_apart)
        {
            var (one, two) = (Told(now, decision, a, mine), Told(now, decision, b, theirs));
            _apart = one != two;
            if (_apart && Judge(now, decision, mine, theirs, one, two) is { } difference)
                lock (thread.Lines)
                    thread.Lines.Add(JsonSerializer.Serialize(difference, Json));
        }
        thread.Answers.Add(mine);
        return mine;
    }

    /// <summary>The plan behind an action: the bot's own, with its targets, mode, and the attack or block that passing goes with, or the bare action.</summary>
    static Plan Of(Bot by, DecisionResponse r) => by.Behind() is { } plan && plan.Action == r.Index ? plan : new Plan(r.Index);

    /// <summary>An answer in words: the same words, the same play (of two lands alike, it's no matter which).</summary>
    public static string Told(Game now, Decision decision, Bot by, DecisionResponse r)
    {
        var state = now.State;
        if (decision is ChooseAction choose)
        {
            // (Passing with no attack or no block is passing: one bot had that as its only plan, the other among several. If the declaration turns out another, that is told then.)
            var plan = Of(by, r);
            return (plan with { Attackers = plan.Attackers is { Count: 0 } ? null : plan.Attackers, Blocks = plan.Blocks is { Count: 0 } ? null : plan.Blocks }).Describe(state, choose.Options);
        }
        string Name(ObjectId id)
        {
            if (state.Object(id) is not { } x)
                return $"#{id.Value}";
            if (x.Zone != Zone.Battlefield)
                return $"{x.Card.Name} ({x.Zone})";
            var alike = SearchAgent.Alike(state, new TargetRef(id, null), fighting: true);
            return alike.StartsWith(x.Card.Name, StringComparison.Ordinal) ? alike : $"{(x.FaceDown ? "face-down" : x.Card.Name)} #{id.Value}";
        }
        string Target(TargetRef target) => target.Object is { } id ? Name(id) : target.ToString();
        return string.Join("; ", new[]
        {
            decision is ChooseOne one && r.Index >= 0 && r.Index < one.Options.Count ? one.Options[r.Index] : decision is ChooseOne ? $"{r.Index}" : null,
            decision is YesNo ? r.Yes ? "yes" : "no" : null,
            decision is ChooseNumber ? $"{r.Number}" : null,
            r.Cancel ? "cancel" : null,
            r.Text,
            r.Targets is { Count: > 0 } targets ? string.Join(" + ", decision is ChooseTargets ? targets.Select(Target).Order(StringComparer.Ordinal) : targets.Select(Target)) : null,
            r.Objects is { Count: > 0 } objects ? string.Join(" + ", objects.Select(Name)) : null,
            r.Blocks is { Count: > 0 } blocks ? string.Join(" + ", blocks.Select(x => $"{Name(x.Blocker)} blocks {Name(x.Attacker)}").Order(StringComparer.Ordinal)) : null,
            r.Attacks is { Count: > 0 } attacks ? string.Join(" + ", attacks.Select(x => $"{Name(x.Attacker)} at {Target(x.Defender)}").Order(StringComparer.Ordinal)) : null,
            r.Amounts is { Count: > 0 } amounts ? string.Join(",", amounts) : null,
        }.Where(x => !string.IsNullOrEmpty(x)).DefaultIfEmpty("nothing"));
    }

    Difference Judge(Game now, Decision decision, DecisionResponse mine, DecisionResponse theirs, string one, string two)
    {
        var state = now.State;
        var clock = Stopwatch.StartNew();
        List<(string Told, DecisionResponse Response, Bot By)> Ask(Func<int, Bot> make, int votes) => Enumerable.Range(1, votes).Select(s =>
        {
            var agent = make(s * 7919);
            var response = agent.Agent.Decide(now, decision);
            return (Told(now, decision, agent, response), response, agent);
        }).ToList();
        static (string Told, DecisionResponse Response, Bot By) Most(List<(string Told, DecisionResponse Response, Bot By)> asked) =>
            asked.GroupBy(x => x.Told).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).First().First();
        var (withAll, withNone) = (Ask(s => setup.A(s), setup.Votes), Ask(setup.B, setup.Votes));
        var (first, second) = (Most(withAll), Most(withNone));
        var lasts = first.Told != second.Told;
        // (Told of a difference that is luck: the two answers given.)
        var (p, q) = lasts ? (first.Told, second.Told) : (one, two);
        double Share(List<(string Told, DecisionResponse, Bot)> asked, string told) => asked.Count(x => x.Told == told) / (double)asked.Count;
        var kind = decision is ChooseAction ? "action" : Asked(decision);
        var difference = new Difference(game, decision.Player.Value, deck, against, Choices, state.Turn, state.Step.ToString(), state.ActivePlayer == decision.Player, kind, p, q,
            [Share(withAll, p), Share(withAll, q), Share(withNone, p), Share(withNone, q)], lasts, Sign: lasts && one == q && two == p ? -1 : 1, Near: NearLethal(state), Board: GameText.Position(state));
        var asking = clock.Elapsed.TotalSeconds;
        if (!lasts)
            return difference with { Seconds = [Math.Round(asking, 1)] };

        clock.Restart();
        bool Differs(IReadOnlyList<string> off) => Most(Ask(s => setup.Less(off, s), Math.Max(3, setup.Votes * 3 / 4))).Told == q;
        var by = setup.Each ? [.. setup.Settings.Where(x => Differs([x]))] : Behind(setup.Settings, Differs);
        var finding = clock.Elapsed.TotalSeconds;
        difference = difference with { By = [.. by], Chance = setup.Share, Seconds = [Math.Round(asking, 1), Math.Round(finding, 1), 0] };
        if (setup.Share < 1 && new Random(Seeds.Combine(game, Choices, decision.Player.Value)).NextDouble() >= setup.Share)
            return difference with { Why = NotDrawn };
        List<double[]> told = [];
        var spent = 0.0;
        foreach (var judge in (IReadOnlyList<Func<int, IDecisionMaker>>)[setup.Strong, .. setup.Others ?? []])
        {
            var (ends, why) = decision is ChooseAction choose ? (PlayedOn(now, choose, [Of(first.By, first.Response), Of(second.By, second.Response)], judge), null) : PlayedOn(decision, first.Response, second.Response, judge);
            spent += ends?.Sum(x => x.Sum(y => y.Seconds)) ?? 0;
            difference = difference with { Seconds = [Math.Round(asking, 1), Math.Round(finding, 1), Math.Round(spent, 1)] };
            if (ends is null)
                return difference with { Why = why };
            var apart = ends[0].Zip(ends[1], (x, y) => 100 * (x.Worth - y.Worth)).ToList();
            var mean = apart.Average();
            told.Add([Math.Round(mean, 2), Math.Round(Math.Sqrt(apart.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, apart.Count - 1) / apart.Count), 2)]);
        }
        return difference with { Deals = setup.Deals, Points = told[0][0], Error = told[0][1], Others = told.Count > 1 ? [.. told.Skip(1)] : null };
    }

    const string NotDrawn = "not drawn (share)";

    /// <summary>What was asked, without what differs from one time to the next.</summary>
    static string Asked(Decision decision) => $"{decision.GetType().Name}: {(decision.Prompt ?? "").Split('\n')[0]}";

    /// <summary>The settings that make the difference: halves are turned off till one is left, or till only both halves together do it.</summary>
    public static IReadOnlyList<string> Behind(IReadOnlyList<string> settings, Func<IReadOnlyList<string>, bool> differs)
    {
        while (settings.Count > 1)
        {
            List<string> front = [.. settings.Take(settings.Count / 2)], back = [.. settings.Skip(settings.Count / 2)];
            if (differs(front))
                settings = front;
            else if (differs(back))
                settings = back;
            else
                break;
        }
        return settings;
    }

    static double Worth(SearchAgent a, SearchAgent.StudiedPlayout x, int fromTurn, PlayerId me) => x.Won is { } won ? won ? 1 : 0 : x.At.LastOrDefault(s => s is not null) is { } end ? a.Judged(end, fromTurn, me) : 0.5;

    /// <summary>Two actions, each played on.</summary>
    List<List<(double Worth, double Seconds)>> PlayedOn(Game now, ChooseAction choose, List<Plan> plans, Func<int, IDecisionMaker> judge) =>
        a.Study(now, choose.Player, choose.Options, plans, setup.Deals, Choices, setup.Turns, whole: false, players: judge)
            .Select(x => x.Select(y => (Worth(a, y, now.State.Turn, choose.Player), y.Seconds)).ToList()).ToList();

    /// <summary>Two answers on the way of a play, each played on: the same way there, then what follows, dealt anew from the next action on.</summary>
    (List<List<(double Worth, double Seconds)>>, string) PlayedOn(Decision decision, DecisionResponse first, DecisionResponse second, Func<int, IDecisionMaker> judge) =>
        thread.From is null ? (null, "before the first action") : PlayedOn(a, setup.A, thread.From, thread.Answers, decision, [first, second], setup.Deals, Choices, setup.Turns, judge);

    /// <summary>Answers to a question that comes up on the way of a play, each played on (see <see cref="Setup"/>): how it stood at the end of each deal, the same deals for each answer; or why it couldn't be.</summary>
    /// <param name="by">Whose evaluation counts where a game isn't over.</param>
    /// <param name="rest">Who answers what else is asked before the next action, from a seed.</param>
    /// <param name="from">The game as a player was last asked for an action, and <paramref name="given"/> every answer since (<see cref="Game.Way"/>).</param>
    public static (List<List<(double Worth, double Seconds)>> Ends, string Why) PlayedOn(SearchAgent by, Func<int, SearchAgent> rest, Game from, IReadOnlyList<DecisionResponse> given, Decision decision, IReadOnlyList<DecisionResponse> answers,
        int deals, int number, int turns, Func<int, IDecisionMaker> judge)
    {
        List<List<(double, double)>> ends = [];
        foreach (var answer in answers)
        {
            var script = new Script(given, answer, decision.GetType(), rest(7919), rest(2 * 7919));
            var copy = from.Copy([script, script]);
            try
            {
                copy.Continue();
            }
            catch (Reached)
            {
            }
            catch (Exception ex)
            {
                return (null, $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]}");
            }
            if (script.At is null)
            {
                if (!copy.State.Over)
                    return (null, "nothing asked after it");
                var worth = copy.State.Winner is not { } winner ? 0.5 : winner == decision.Player ? 1 : 0;
                ends.Add([.. Enumerable.Repeat((worth, 0.0), deals)]);
                continue;
            }
            ends.Add([.. by.Study(script.At, decision.Player, null, [null], deals, number, turns, whole: false, players: judge)[0].Select(x => (Worth(by, x, script.At.State.Turn, decision.Player), x.Seconds))]);
        }
        return (ends, null);
    }

    /// <summary>For a copy that is kept and never asked.</summary>
    sealed class Nobody : IDecisionMaker
    {
        public static readonly Nobody Instance = new();
        public DecisionResponse Decide(GameState state, Decision decision) => throw new InvalidOperationException("This copy is kept, not played.");
    }

    sealed class Reached : Exception;

    /// <summary>Both seats of a copy: the answers given, then one of the two, then what the bot answers till a player is asked for an action again, where the copy is kept (<see cref="At"/>).</summary>
    sealed class Script(IReadOnlyList<DecisionResponse> given, DecisionResponse answer, Type asked, SearchAgent one, SearchAgent other) : IGameDecisionMaker
    {
        int _next;

        public Game At { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game now, Decision decision)
        {
            if (_next < given.Count)
                return given[_next++];
            if (_next++ == given.Count)
                return decision.GetType() == asked ? answer : throw new InvalidOperationException($"asked {decision.GetType().Name}, not {asked.Name}: the way there went otherwise");
            if (decision is ChooseAction { Paying: null })
            {
                At = now.Copy([Nobody.Instance, Nobody.Instance]);
                throw new Reached();
            }
            return (decision.Player.Value == 0 ? one : other).Decide(now, decision);
        }
    }

    /// <summary>What a file of comparisons says, setting by setting: how often it changes a choice that lasts, what each is worth, and what all of them come to a game.</summary>
    public static IEnumerable<string> Summary(IEnumerable<string> lines)
    {
        List<Difference> differences = [];
        List<Finished> games = [];
        foreach (var line in lines.Where(x => x.Length > 0))
            if (line.StartsWith("{\"done\"", StringComparison.Ordinal))
                games.Add(JsonSerializer.Deserialize<Finished>(line, Json));
            else if (line.StartsWith("{\"game\"", StringComparison.Ordinal))
                differences.Add(JsonSerializer.Deserialize<Difference>(line, Json));
        if (games.Count == 0)
            yield break;
        var whole = games.Where(x => x.Error is null).Select(x => x.Done).ToHashSet();
        differences = differences.Where(x => whole.Contains(x.Game)).ToList();
        var lasting = differences.Where(x => x.Lasts).ToList();
        var judged = lasting.Where(x => x.Points is not null).ToList();
        // By game, both seats together: a game is what was picked, and its choices hang together.
        (double Mean, double Within) PerGame(IEnumerable<Difference> of, Func<Difference, double> what)
        {
            var sums = whole.ToDictionary(x => x, _ => 0.0);
            foreach (var x in of)
                sums[x.Game] += what(x) / 2;
            var mean = sums.Values.Average();
            return (mean, 1.96 * Math.Sqrt(sums.Values.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, sums.Count - 1) / sums.Count));
        }
        string Points(IReadOnlyCollection<Difference> of)
        {
            if (of.Count == 0)
                return "      -        ";
            var mean = of.Average(x => x.Points.Value);
            return of.Count == 1 ? $"{mean,+6:+0.0;-0.0} ±{1.96 * of.First().Error,4:0.0} (1)" : $"{mean,+6:+0.0;-0.0} ±{1.96 * Math.Sqrt(of.Sum(x => (x.Points.Value - mean) * (x.Points.Value - mean)) / (of.Count - 1) / of.Count),4:0.0}";
        }
        string Row(string name, IReadOnlyCollection<Difference> of)
        {
            var known = of.Where(x => x.Points is not null).ToList();
            var total = PerGame(known, x => x.Points.Value * x.Sign / x.Chance);
            return $"  {name,-28} {of.Count,5} {of.Count / 2.0 / whole.Count,7:0.000}   {Points(known)}   {total.Mean,+7:+0.00;-0.00} ±{total.Within:0.00}";
        }
        yield return $"{whole.Count} games ({games.Count - whole.Count} more threw), both seats: {games.Sum(x => x.Choices)} choices, {differences.Count} answered otherwise, {differences.Count - lasting.Count} of them luck, {lasting.Count} lasting, {judged.Count} of those played on";
        yield return $"  {"setting",-28} {"times",5} {"a game",7}   {"points each",-15}   points a game, for one player";
        foreach (var by in lasting.GroupBy(x => x.By is { Length: 1 } one ? one[0] : x.By is { Length: 0 } ? "none by itself" : "several").OrderByDescending(x => x.Count()))
            yield return Row(by.Key, by.ToList());
        yield return Row("all", lasting);
        for (var other = 0; judged.Any(x => x.Others?.Length > other); other++)
        {
            var at = other;
            yield return Row($"all, by judge {at + 2}", lasting.Select(x => x.Others?.Length > at ? x with { Points = x.Others[at][0], Error = x.Others[at][1] } : x with { Points = null }).ToList());
        }
        if (games.Any(x => x.Near > 0))
            yield return $"  choices with a lethal attack near (all of a player's creatures, before blocks): {games.Sum(x => x.Near)} of {games.Sum(x => x.Choices)}; of the lasting differences {lasting.Count(x => x.Near)} of {lasting.Count}";
        foreach (var kind in lasting.GroupBy(x => x.Kind == "action" ? "actions" : "choices on the way").OrderBy(x => x.Key, StringComparer.Ordinal))
            yield return Row(kind.Key, kind.ToList());
        foreach (var why in lasting.Where(x => x.Points is null).GroupBy(x => x.Why).OrderByDescending(x => x.Count()))
            yield return $"  not played on, {why.Count()}: {why.Key}";
        yield return $"  {games.Sum(x => x.Seconds) / 3600:0.0} hours of games, one after another; asking again {differences.Sum(x => x.Seconds?.ElementAtOrDefault(0) ?? 0) / 3600:0.00}, finding the setting {lasting.Sum(x => x.Seconds?.ElementAtOrDefault(1) ?? 0) / 3600:0.00}, played on {lasting.Sum(x => x.Seconds?.ElementAtOrDefault(2) ?? 0) / 3600:0.0} thread-hours";
    }
}
