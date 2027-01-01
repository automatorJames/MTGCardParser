using System.Collections.Immutable;
using System.Diagnostics;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// Choices asked for while something resolves or is cast (<see cref="SearchOptions.Within"/>): what to discard, which card to take, what stays on top, a mode, a sacrifice, yes or no.
/// <para>
/// A game can be copied only where a player has priority, so such a choice is come to again: the game as a player last had priority (<see cref="Game.Way"/>) is copied with the hidden
/// cards dealt again, everyone answers as they did, and at this question the answers part, each played on as any plan is. The cards are dealt as the player knows them now: what it has
/// drawn or been shown on the way lies where it lay, everything else changes places. A deal on which the game doesn't come to the same question, with all that the player sees the same, is thrown away.
/// </para>
/// <para>
/// It is played on through the player's own next turn, a turn further than a play is on its own: a card taken or kept shows its worth when it can be used (Winter's Intervention taken over the Swamp that
/// two spells in hand waited for scored 48% to 44% through the opponent's turn, and 76% to 90% through its own).
/// </para>
/// </summary>
public sealed partial class SearchAgent
{
    /// <summary>The most answers weighed, the fallback's among them.</summary>
    const int MostAnswers = 6;

    /// <summary>The last choice on the way that was weighed: the question, and each answer in words with its rollouts and mean, best first; null when the last wasn't.</summary>
    public (string Prompt, IReadOnlyList<(string Answer, int Rollouts, double WinChance, DecisionResponse Response)> Answers, string Taken)? LastWithin { get; private set; }

    /// <summary>The answer the rollouts like best; the fallback's own where there is nothing to weigh, null where it isn't for them.</summary>
    DecisionResponse Within(Game game, Decision decision)
    {
        LastWithin = null;
        var (state, me) = (game.State, decision.Player);
        if (decision is not (ChooseTargets or ChooseOne or YesNo or ChooseNumber) || state.DecidingFor(me) != me || AboutMana(decision) || game.Way is not { Answers.Count: > 0 } way)
            return null;
        var preferred = fallback.Decide(state, decision);
        var answers = Answers(state, decision, preferred);
        // (Two rollouts an answer say little: with no time for more, the fallback's word stands.)
        if (answers.Count < 2 || Affords < answers.Count * 3)
            return preferred;

        var clock = Stopwatch.StartNew();
        var number = ++Stats.Within;
        var hidden = HiddenInformation.Hidden(state, me);
        var (total, counts) = (new double[answers.Count], new int[answers.Count]);
        var remaining = Enumerable.Range(0, answers.Count).ToList();
        var rounds = (int)Math.Ceiling(Math.Log2(answers.Count));
        // (With a time to keep to, what hasn't begun when it is up isn't played, all answers on the same deals as far as it goes.)
        var until = _thinking is null ? double.MaxValue : _thinking.Elapsed.TotalSeconds + Math.Max(0, Left) / 2;
        bool Late() => _thinking is { } spent && spent.Elapsed.TotalSeconds > until;
        double Mean(int c) => counts[c] == 0 ? -1 : total[c] / counts[c];
        void Play((int Answer, int Deal)[] jobs)
        {
            if (_thinking is not null)
                jobs = [.. jobs.OrderBy(x => x.Deal)];
            var results = new (double? Worth, bool Thrown)[jobs.Length];
            var taken = -1;
            void Work()
            {
                while (Interlocked.Increment(ref taken) is var i && i < jobs.Length && !Late())
                    results[i] = PlayedFrom(way, state, hidden, decision, answers[jobs[i].Answer].Response, Seed(-2_000_000 - number, jobs[i].Deal));
            }
            // (Asked in the middle of a resolution, with that already on the stack: threads of its own, not the pool's or the caller's.)
            var threads = Enumerable.Range(0, Math.Min(jobs.Length, _options.Parallelism ?? Environment.ProcessorCount)).Select(_ => new Thread(Work, 64 << 20) { IsBackground = true }).ToList();
            threads.ForEach(x => x.Start());
            threads.ForEach(x => x.Join());
            for (var i = 0; i < jobs.Length; i++)
            {
                Stats.WithinRollouts++;
                if (results[i].Thrown)
                    Stats.WithinThrown++;
                if (results[i].Worth is not { } worth)
                    continue;
                total[jobs[i].Answer] += worth;
                counts[jobs[i].Answer]++;
            }
        }
        var next = 0;
        var played = new int[answers.Count];
        while (true)
        {
            var each = Math.Max(4, _options.Rollouts / (remaining.Count * rounds));
            if (_thinking is not null)
                each = Math.Clamp(Affords / remaining.Count, next == 0 ? 3 : 1, each);
            Play(remaining.SelectMany(c => Enumerable.Range(next, each).Select(j => (Answer: c, Deal: j))).ToArray());
            next += each;
            foreach (var c in remaining)
                played[c] = next;
            // (A question no deal leads to again isn't weighed: the fallback's word stands.)
            if (counts.All(x => x == 0))
            {
                Stats.WithinGivenUp++;
                Stats.WithinSeconds += clock.Elapsed.TotalSeconds;
                Stats.Slowest = Math.Max(Stats.Slowest, clock.Elapsed.TotalSeconds);
                return preferred;
            }
            // (The fallback's answer comes first, wins a tie, and is played on to the last round.)
            remaining = [.. remaining.OrderByDescending(Mean).ThenBy(c => c)];
            if (remaining.Count <= 2 || remaining.Skip(2).All(c => c == 0) || Late())
                break;
            var halved = remaining.Take((remaining.Count + 1) / 2).ToList();
            if (!halved.Contains(0))
                halved.Add(0);
            remaining = halved;
        }
        var best = remaining[0];
        if (Mean(0) >= Mean(best) - _options.PriorMargin * Scale(Mean(best)))
            best = 0;
        // Better: of the opponent's creatures the better one where two score level, both on the same deals.
        if (_options.Better && decision is ChooseTargets aiming && answers[best].Response.Targets is [var aimed])
        {
            var least = Mean(best) - _options.PriorMargin * Scale(Mean(best));
            var others = Enumerable.Range(0, answers.Count).Where(c => c != best && answers[c].Response.Targets is [var other] && BetterTargets.Better(state, aiming, other, aimed)).ToList();
            foreach (var c in others.Where(c => played[c] < next))
            {
                Play(Enumerable.Range(played[c], next - played[c]).Select(j => (c, j)).ToArray());
                played[c] = next;
            }
            if (others.Where(c => counts[c] > 0 && Mean(c) >= least).OrderByDescending(Mean).Cast<int?>().FirstOrDefault() is { } better)
            {
                best = better;
                Stats.Bettered++;
            }
        }
        if (best != 0)
            Stats.WithinOtherwise++;
        Stats.WithinSeconds += clock.Elapsed.TotalSeconds;
        Stats.Slowest = Math.Max(Stats.Slowest, clock.Elapsed.TotalSeconds);
        LastWithin = (decision.Prompt, [.. Enumerable.Range(0, answers.Count).OrderByDescending(Mean).ThenBy(c => c).Select(c => (answers[c].Told, counts[c], Mean(c), answers[c].Response))], answers[best].Told);
        return answers[best].Response;
    }

    /// <summary>What mana to make or pay with: the payment's to know, and asked too often.</summary>
    static bool AboutMana(Decision decision) =>
        decision.Prompt is Game.DelvePrompt || decision is ChooseOne { Prompt: { } asked } && (asked == "Choose a color" || asked.StartsWith("Choose ", StringComparison.Ordinal) && asked.Contains("mana", StringComparison.Ordinal));

    /// <summary>The answers that differ, the fallback's first.</summary>
    List<(string Told, DecisionResponse Response)> Answers(GameState state, Decision decision, DecisionResponse preferred)
    {
        List<(string Told, DecisionResponse Response)> answers = [];
        void Add(string told, DecisionResponse response)
        {
            if (answers.Count < MostAnswers && answers.All(x => x.Told != told))
                answers.Add((told, response));
        }
        switch (decision)
        {
            case YesNo:
                Add(preferred.Yes ? "yes" : "no", preferred);
                Add(preferred.Yes ? "no" : "yes", new(Yes: !preferred.Yes));
                break;
            case ChooseOne one:
                Add(one.Options.ElementAtOrDefault(preferred.Index) ?? $"{preferred.Index}", preferred);
                for (var i = 0; i < one.Options.Count; i++)
                    Add(one.Options[i], DecisionResponse.Choose(i));
                break;
            case ChooseNumber number:
                Add($"{preferred.Number}", preferred);
                foreach (var n in number.Max - number.Min < MostAnswers ? Enumerable.Range(number.Min, number.Max - number.Min + 1) : [number.Min, number.Max])
                    Add($"{n}", new(Number: n));
                break;
            // (Picks that have to fit together: that or nothing.)
            case ChooseTargets { Suggested.Count: > 0 }:
                Add("as suggested", preferred);
                Add("none", DecisionResponse.Of(Array.Empty<TargetRef>()));
                break;
            case ChooseTargets targets when targets.Min < targets.Candidates.Count && !preferred.Cancel:
                var given = (preferred.Targets ?? []).Where(targets.Candidates.Contains).ToImmutableList();
                string Of(TargetRef x) => x.Object is { } id && state.Object(id) is { } card && (card.Zone != Zone.Battlefield) ? $"{card.Card.Name} ({card.Zone}{(card.Owner == targets.Player ? "" : ", theirs")})" : Alike(state, x);
                void Set(ImmutableList<TargetRef> set)
                {
                    if (set.Count >= targets.Min && set.Count <= targets.Max)
                        Add(set.Count == 0 ? "none" : string.Join(" + ", set.Select(Of).Order(StringComparer.Ordinal)), DecisionResponse.Of(set));
                }
                Add(given.Count == 0 ? "none" : string.Join(" + ", given.Select(Of).Order(StringComparer.Ordinal)), preferred);
                // What the fallback would take if those before weren't there.
                List<TargetRef> liked = [];
                var left = targets.Candidates.DistinctBy(Of).ToImmutableList();
                while (left.Count > 0 && liked.Count < MostAnswers)
                {
                    var next = fallback.Decide(state, targets with { Candidates = left, Min = 1, Max = 1 }).Targets?.Where(left.Contains).Cast<TargetRef?>().FirstOrDefault() ?? left[0];
                    liked.Add(next);
                    left = left.Remove(next);
                }
                Set([]);
                if (targets.Max == 1 || targets.Min <= 1 && targets.Candidates.Count <= 2)
                {
                    foreach (var x in liked)
                        Set([x]);
                    Set(targets.Candidates);
                }
                else if (targets.Min == targets.Max)
                    // (One of those chosen for one that isn't, the likeliest first.)
                    foreach (var x in liked.Where(x => given.All(y => Of(y) != Of(x))))
                        foreach (var y in given.Reverse())
                            Set(given.Replace(y, x));
                else
                {
                    Set(targets.Candidates);
                    foreach (var x in liked)
                        Set(given.FirstOrDefault(y => Of(y) == Of(x), x) is var same && given.Contains(same) ? given.Remove(same) : given.Add(x));
                    foreach (var x in liked)
                        Set([x]);
                }
                break;
        }
        return answers;
    }

    /// <summary>One answer played on, on one deal: its worth as a chance of winning, null when the copy failed, and whether the deal was thrown away.</summary>
    (double? Worth, bool Thrown) PlayedFrom((Game From, IReadOnlyList<(Decision Asked, DecisionResponse Answer)> Answers) way, GameState now, HashSet<ObjectId> hidden, Decision decision, DecisionResponse answer, int seed)
    {
        var me = decision.Player;
        var decks = _options.Decks;
        var dealt = _options.Redeal
            ? HiddenInformation.Redeal(way.From.State, me, new Random(seed), decks is null ? null : (opponent, count, rng) => decks.Deal(now, me, opponent, count, rng), now)
            : null;
        IDecisionMaker Player(int s) => _options.Ganged ? new Ganging(_policy(s)) : _policy(s);
        var retold = new Retold(way.Answers, now, hidden, decision, answer, seed);
        // (On the game's own random stream as far as this question, so that a coin falls as it fell; on one of the deal's own from there.)
        var copy = way.From.Copy([.. now.Players.Select(p => new Retelling(retold, Player(p.Id == me ? seed ^ 0x5bd1e995 : seed + 7919 * (p.Id.Value + 1))))], state: dealt);
        try
        {
            copy.Continue(maxTurns: int.MaxValue, throughTurn: now.Turn + Math.Max(_options.Horizon, now.ActivePlayer == me ? 2 : 1), pastSkips: _options.PastSkips);
        }
        catch (Otherwise)
        {
            return (null, true);
        }
        catch (Exception)
        {
            return (null, false);
        }
        return retold.Arrived ? (Outcome(copy.State, now.Turn, me, Judge(copy.State, copy.State, me)), false) : (null, true);
    }

    /// <summary>The game went another way than it had.</summary>
    sealed class Otherwise : Exception;

    /// <summary>How far a copy has come on the way to the question, both seats together.</summary>
    sealed class Retold(IReadOnlyList<(Decision Asked, DecisionResponse Answer)> given, GameState now, HashSet<ObjectId> hidden, Decision question, DecisionResponse answer, int seed)
    {
        int _next;

        public bool Arrived { get; private set; }

        /// <summary>What was answered then, or the answer weighed; null once that is given.</summary>
        public DecisionResponse Next(Game game, Decision asked)
        {
            if (Arrived)
                return null;
            if (_next < given.Count)
                return given[_next++] is var (then, said) && Fits(then, asked, said) ? said : throw new Otherwise();
            if (!Same(question, asked) || !LooksAlike(game.State))
                throw new Otherwise();
            Arrived = true;
            game.Reseed(seed);
            return answer;
        }

        /// <summary>Whether it is the question asked then, as far as the answer goes. (Among cards the player hasn't seen, or has and they were shuffled since, others may be offered.)</summary>
        static bool Fits(Decision then, Decision asked, DecisionResponse said) => then.GetType() == asked.GetType() && then.Player == asked.Player && asked switch
        {
            ChooseAction choose => choose.Options.Count == ((ChooseAction)then).Options.Count,
            ChooseTargets targets => said.Targets?.All(targets.Candidates.Contains) != false,
            ChooseOne one => one.Options.Count == ((ChooseOne)then).Options.Count,
            _ => true,
        };

        static bool Same(Decision one, Decision other) => one.GetType() == other.GetType() && one.Player == other.Player && one.Prompt == other.Prompt && (one, other) switch
        {
            (ChooseTargets x, ChooseTargets y) => x.Min == y.Min && x.Max == y.Max && x.Candidates.SequenceEqual(y.Candidates),
            (ChooseOne x, ChooseOne y) => x.Options.SequenceEqual(y.Options),
            (ChooseNumber x, ChooseNumber y) => x.Min == y.Min && x.Max == y.Max,
            _ => true,
        };

        /// <summary>Whether all that the player sees is as it is in the game.</summary>
        bool LooksAlike(GameState there) =>
            there.Turn == now.Turn && there.Step == now.Step && there.Stack.Count == now.Stack.Count && there.Battlefield.Count() == now.Battlefield.Count()
            && there.Players.Zip(now.Players).All(x => x.First.Life == x.Second.Life && x.First.Poison == x.Second.Poison && x.First.Library.Count == x.Second.Library.Count && x.First.Hand.Count == x.Second.Hand.Count
                && x.First.Graveyard.SequenceEqual(x.Second.Graveyard) && x.First.Exile.SequenceEqual(x.Second.Exile))
            && now.Objects.Values.All(x => hidden.Contains(x.Id) || there.Object(x.Id) is { } y && y.Zone == x.Zone && y.Card.Name == x.Card.Name && y.Tapped == x.Tapped && y.Damage == x.Damage && y.Controller == x.Controller);
    }

    sealed class Retelling(Retold retold, IDecisionMaker then) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game game, Decision decision) =>
            retold.Next(game, decision) ?? (then is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : then.Decide(game.State, decision));
    }
}
