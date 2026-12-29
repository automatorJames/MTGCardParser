using System.Collections.Concurrent;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// What good players made of close choices (<see cref="StrongChoice"/>) while the opponent was thinking, for the bot to use when it comes to them. Kept by what the bot may see of the position
/// (<paramref name="seen"/>), so that a word is given wherever the bot couldn't tell the position from the one played out, and nothing else is: which plays of the opponent's were
/// guessed at, from what hand, and whether a guess was right are never said.
/// </summary>
/// <param name="seen">A position as a player may see it, in words: equal for two positions that player can't tell apart.</param>
/// <param name="threads">Playouts at once at most.</param>
public sealed class IdlePlayouts(Func<GameState, PlayerId, string> seen, int threads)
{
    /// <summary>One plan on one deal: its word at the end, and the one after a turn, there sooner (null: not yet; not a number: it failed).</summary>
    internal sealed class Playout
    {
        public double? Word, Early;
        public bool Begun;
        /// <summary>Its last place in the queue: an older one is void.</summary>
        public long Ticket;
    }

    readonly ConcurrentDictionary<string, ConcurrentDictionary<string, Playout[]>> _positions = new();
    readonly PriorityQueue<(Playout Of, long Ticket, Action<Playout> Play, CancellationToken Wanted), (int, long)> _queue = new();
    readonly CancellationTokenSource _closed = new();
    long _tickets;
    int _working;

    /// <summary>Of a position, each plan's playouts, deal by deal.</summary>
    internal ConcurrentDictionary<string, Playout[]> At(GameState state, PlayerId player) => _positions.GetOrAdd(seen(state, player), _ => new());

    /// <summary>Set once the game is over: what still runs is given up.</summary>
    internal CancellationToken Closed => _closed.Token;

    public void Close() => _closed.Cancel();

    /// <summary>How many positions were played out, in part or whole.</summary>
    public int Positions => _positions.Count(x => !x.Value.IsEmpty);

    /// <summary>How many playouts are done, over all positions.</summary>
    public int Playouts => _positions.Sum(x => x.Value.Sum(y => y.Value.Count(z => z.Word is not null)));

    /// <summary>Has a playout done, unless it is under way or done: those of a lower <paramref name="rank"/> first, and not begun any more once <paramref name="wanted"/> is cancelled. One begun is seen through, for the position may well be asked for again.</summary>
    internal void Want(Playout playout, int rank, Action<Playout> play, CancellationToken wanted)
    {
        lock (_queue)
        {
            if (playout.Begun || _closed.IsCancellationRequested)
                return;
            playout.Ticket = ++_tickets;
            _queue.Enqueue((playout, playout.Ticket, play, wanted), (rank, playout.Ticket));
            if (_working >= threads)
                return;
            _working++;
        }
        // (Threads of their own, as a search within a game within a search goes deep, and behind whatever else the computer does.)
        new Thread(Work, 64 << 20) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "playing out ahead" }.Start();
    }

    void Work()
    {
        while (true)
        {
            Playout playout;
            Action<Playout> play;
            lock (_queue)
                while (true)
                {
                    if (_closed.IsCancellationRequested || !_queue.TryDequeue(out var next, out _))
                    {
                        _working--;
                        return;
                    }
                    if (next.Of.Begun || next.Ticket != next.Of.Ticket || next.Wanted.IsCancellationRequested)
                        continue;
                    (playout, play) = (next.Of, next.Play);
                    playout.Begun = true;
                    break;
                }
            try
            {
                play(playout);
            }
            catch (Exception)
            {
                playout.Word ??= double.NaN;
            }
        }
    }
}

public sealed partial class SearchAgent
{
    /// <summary>With it, a close choice is made by what is in it already, and none is played out while the game waits for this bot; <see cref="ThinkAhead"/> fills it.</summary>
    public IdlePlayouts Idle { get; set; }

    /// <summary>Told what is thought ahead as it goes on: for reading, never for the bot.</summary>
    public Action<string> Told { get; set; }

    /// <summary>Set in the bot that thinks ahead: how likely the way it is on is (0 the likeliest), how many close choices it has come to on it, and what stops it.</summary>
    (int Rank, int Met, CancellationToken Stop)? _ahead;

    /// <summary>So many close choices are thought of on one way.</summary>
    const int FurthestAhead = 8;

    /// <summary>Thrown out of a game thought ahead where there is no more to think of on that way.</summary>
    sealed class ThoughtOut : Exception;

    /// <summary>A plan by the numbers of what it names, the same for the same plan listed again.</summary>
    static string Numbered(Plan plan)
    {
        static string Response(DecisionResponse r) => $"{r.Index},{r.Yes},{r.Number},{r.Text},{string.Join(' ', r.Targets ?? [])},{string.Join(' ', r.Objects ?? [])}";
        return $"{plan.Action}|{(plan.Attackers is { } sent ? string.Join(',', sent.Select(x => x.Value).Order()) : "-")}|{(plan.Blocks is { } blocks ? string.Join(',', blocks.Select(x => $"{x.Blocker.Value}:{x.Attacker.Value}").Order(StringComparer.Ordinal)) : "-")}"
            + $"|{(plan.Targets is { } targets ? string.Join(',', targets) : "-")}|{plan.Mode}|{(plan.Answer is { } answer ? $"{answer.At} {answer.Prompt} {Response(answer.Response)}" : "-")}|{(plan.Then is { } then ? string.Join(';', then.Select(x => $"{x.Key} {Numbered(x.Plan)}")) : "-")}";
    }

    /// <summary>The choice between the plans near the best one by what was played out while the opponent was thinking: the best one, where that isn't known.</summary>
    Plan ByIdleWords(Game game, PlayerId me, Plan best, List<(Plan Plan, double Mean)> near)
    {
        var strong = _options.Strong;
        var position = Idle.At(game.State, me);
        if (_ahead is { } ahead)
        {
            if (ahead.Met >= FurthestAhead || ahead.Stop.IsCancellationRequested)
                throw new ThoughtOut();
            _ahead = ahead with { Met = ahead.Met + 1 };
            // (What it comes to further on on this way is thought of at once, as if the words were to change nothing: the way is gone again once they are there.)
            WantPlayedOut(game, me, near, position, ahead.Rank + ahead.Met, ahead.Stop);
        }
        var known = near.Select(x => (x.Plan, x.Mean, Playouts: position.GetValueOrDefault(Numbered(x.Plan)))).Where(x => x.Playouts is not null).ToList();
        if (known.Count < 2 || !ReferenceEquals(known[0].Plan, best))
            return best;
        // (Only the deals every plan has been played on, by the word after one turn where the last isn't there for all, as with a time limit. Each is read once: they are still being played.)
        var words = Enumerable.Range(0, strong.Deals).Select(deal =>
        {
            var ends = known.Select(x => x.Playouts[deal].Word).ToList();
            bool Said(List<double?> x) => x.All(y => y is { } word && !double.IsNaN(word));
            if (Said(ends))
                return (Words: ends, Early: false);
            var early = known.Select(x => x.Playouts[deal].Early).ToList();
            return ends.Any(x => x is { } word && double.IsNaN(word)) || !Said(early) ? (null, false) : (Words: early, Early: true);
        }).Where(x => x.Words is not null).ToList();
        if (words.Count == 0)
            return best;
        var said = known.Select((x, i) => (x.Plan, x.Mean, Strong: (double?)words.Average(y => y.Words[i].Value))).ToList();
        var choice = said.MaxBy(x => x.Mean + strong.Weight * words.Count * x.Strong.Value).Plan;
        LastPlayedOut = (said, words.Count, words.Count(x => x.Early), !ReferenceEquals(choice, best), 0, [], [.. words.SelectMany(x => x.Words)]);
        return choice;
    }

    /// <summary>Asks for the plans to be played out, deal by deal, from a copy of the game as it stands.</summary>
    void WantPlayedOut(Game game, PlayerId me, List<(Plan Plan, double Mean)> near, ConcurrentDictionary<string, IdlePlayouts.Playout[]> position, int rank, CancellationToken wanted)
    {
        var (strong, idle) = (_options.Strong, Idle);
        var (turn, decision) = (game.State.Turn, Stats.Decisions);
        Game from = null;
        for (var deal = 0; deal < strong.Deals; deal++)
            foreach (var (plan, _) in near)
            {
                var (its, on) = (position.GetOrAdd(Numbered(plan), _ => [.. Enumerable.Range(0, strong.Deals).Select(_ => new IdlePlayouts.Playout())])[deal], deal);
                if (its.Begun)
                    continue;
                from ??= game.Copy([.. game.State.Players.Select(_ => (IDecisionMaker)new PassiveAgent())], seed: 0);
                double Word(GameState there) => there.Over || strong.Also is null ? Judged(there, turn, me) : (Judged(there, turn, me) + Judged(there, turn, me, strong.Also.WinProbability)) / 2;
                idle.Want(its, rank, x =>
                {
                    var playout = PlayOn(from, me, plan, decision, on, strong.Turns, whole: false, StrongPlayer, TimeSpan.FromSeconds(30), strong.Turns <= 1 ? null : (after, there) =>
                    {
                        if (after == 1)
                            x.Early = Judged(there, turn, me);
                    }, idle.Closed);
                    var end = playout.Leaf is null ? null : playout.At[strong.Turns];
                    // (A game over sooner never came to a turn of its own.)
                    if (end is not null)
                        x.Early ??= Judged(end, turn, me);
                    x.Word = end is null ? double.NaN : Word(end);
                }, wanted);
            }
    }

    /// <summary>What this bot has in mind for the turn, taken over from the one it stands in for.</summary>
    void TakeUp(SearchAgent from) =>
        (_attackPlan, _blockPlan, _kept, _moved, Stats.Decisions) = (from._attackPlan, from._blockPlan, from._kept, from._moved, from.Stats.Decisions);

    /// <summary>
    /// While <paramref name="human"/> thinks over an action: guesses what they'll do and plays this bot's close choices after it out into <see cref="Idle"/>, the likeliest and the next ones first. The guess may know anything (it is made from the player's own hand, and the games go on with the cards as they lie), for nothing of it reaches the bot; the choices are weighed by a bot like this one, which has the
    /// hidden cards dealt again as ever. Call it on a thread of its own with a large stack, while this bot isn't asked for anything.
    /// </summary>
    /// <param name="game">A copy of the game with the player asked for an action (<see cref="Game.Copy"/>), changed by no one else.</param>
    /// <param name="twin">Makes a bot like this one, from the same seed.</param>
    /// <param name="guesser">Makes a bot to say what the player may do, now and later in their turn.</param>
    /// <param name="guesses">How many plays of theirs are followed.</param>
    public void ThinkAhead(Game game, ChooseAction asked, Func<SearchAgent> twin, Func<SearchAgent> guesser, CancellationToken stop, int guesses = 4)
    {
        if (Idle is null || _options.Strong is not { Deals: > 0 })
            return;
        var plays = Guesses(game, asked, guesser(), guesses);
        Told?.Invoke($"guessed {plays.Count}: {string.Join(" / ", plays.Select(x => x.Describe(game.State, asked.Options)))}");
        // (Each way first as it goes by the searches alone, which take little: the playouts asked for on it are under way meanwhile. Then again by what those say, which may lead elsewhere.)
        for (var again = 0; again < 4; again++)
        {
            for (var i = 0; i < plays.Count && !stop.IsCancellationRequested; i++)
            {
                var bot = twin();
                (bot.Idle, bot._ahead) = (Idle, (i, 0, stop));
                bot.TakeUp(this);
                var agents = game.State.Players.Select(p => p.Id == asked.Player ? new Forced(plays[i], game.State.Turn, new Awaited(asked.Player, guesser(), stop)) : (IDecisionMaker)bot).ToList();
                try
                {
                    // (No seed: what is drawn is what will be drawn, so that the bot's choice after its draw can be thought over. It sees that card only once it has it.)
                    game.Copy(agents).Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn + 1);
                }
                catch (ThoughtOut)
                {
                }
                Told?.Invoke($"{plays[i].Describe(game.State, asked.Options)}: {bot._ahead?.Met} close choices, {Idle.Playouts} playouts");
            }
            if (stop.WaitHandle.WaitOne(TimeSpan.FromSeconds(4)))
                return;
        }
    }

    /// <summary>What the player may do, the likeliest first; passing is always among them.</summary>
    static List<Plan> Guesses(Game game, ChooseAction asked, SearchAgent guesser, int most)
    {
        var plays = new List<Plan>();
        guesser.OnSearched = x => plays = [.. x.Options.Where(y => y.Mean is not null).OrderByDescending(y => y.Mean).Select(y => y.Plan)];
        // (Asked in a copy: a bot asked has the game remember where it stood.)
        Plan first = null;
        try
        {
            game.Copy([.. game.State.Players.Select(p => p.Id == asked.Player ? new Asked(guesser, x => first = x) : (IDecisionMaker)new PassiveAgent())], seed: 0).Continue();
        }
        catch (ThoughtOut)
        {
        }
        if (first is not null)
            plays = [first, .. plays.Where(x => Numbered(x) != Numbered(first))];
        bool Passes(Plan x) => asked.Options[x.Action] is PassPriority;
        if (asked.Options.FindIndex(x => x is PassPriority) is var pass and >= 0 && plays.FindIndex(Passes) is var at && (at < 0 || at >= most))
        {
            var passing = at < 0 ? new Plan(pass) : plays[at];
            plays.Remove(passing);
            plays.Insert(Math.Min(plays.Count, most - 1), passing);
        }
        return plays.Take(most).ToList();
    }

    /// <summary>Asks a bot for one action, and ends the game there.</summary>
    sealed class Asked(SearchAgent bot, Action<Plan> told) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => throw new ThoughtOut();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var answer = bot.Decide(game, decision);
            told(bot.LastPlan ?? new Plan(answer.Index));
            throw new ThoughtOut();
        }
    }

    /// <summary>The player after the play guessed at: goes on with their turn as <paramref name="guesser"/> would, blocks so too, and lets everything else happen.</summary>
    sealed class Awaited(PlayerId me, SearchAgent guesser, CancellationToken stop) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => guesser.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (stop.IsCancellationRequested)
                throw new ThoughtOut();
            var state = game.State;
            if (decision is not ChooseAction { Paying: null } choose)
                return guesser.Decide(game, decision);
            var thinks = state.StackIsEmpty && (state.ActivePlayer == me ? state.IsMainPhase || state.Step == Step.BeginCombat : state.Step == Step.DeclareAttackers);
            return thinks ? guesser.Decide(game, decision) : DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority));
        }
    }
}
