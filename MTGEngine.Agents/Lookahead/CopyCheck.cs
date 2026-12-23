using MTGEngine.Core;

namespace MTGEngine.Agents.Lookahead;

/// <summary>
/// Proves that a copy of a game (<see cref="Game.Copy"/>) plays exactly as the original: plays a game, copies it at
/// some of the times a player chooses an action, and plays each copy on with the same random stream and the original's
/// own later choices. Every copy must ask the same decisions, emit the same events and end in the same state as the
/// original did after that point; any difference is a piece of game state the copy didn't carry, such as a field added
/// to <see cref="Game"/> that only some cards use.
/// </summary>
public static class CopyCheck
{
    /// <summary>What a check found: how many copies were played and, for each that differed, where and how.</summary>
    public sealed record Result(int Decisions, int Copies, IReadOnlyList<string> Differences, string OriginalError);

    /// <summary>
    /// Starts a game with <paramref name="start"/> (given the agents to start it with), plays it to
    /// <paramref name="maxTurns"/> with <paramref name="agents"/>, copying it at each action choice
    /// <paramref name="copyAt"/> picks (by its count in the game from 0), and checks every copy: to the end of the game,
    /// or with <paramref name="horizon"/>, through that many turns after the one it was copied in. A copy stopped early
    /// is held to the original's events up to where it stopped; the state is the events applied, so the same events
    /// from the same state are the same state.
    /// </summary>
    public static Result Run(Func<IReadOnlyList<IDecisionMaker>, Game> start, IReadOnlyList<IDecisionMaker> agents, int maxTurns, Func<int, bool> copyAt, int? horizon = null)
    {
        var recording = new Recording(copyAt);
        var game = start(agents.Select(x => (IDecisionMaker)new Recorder(x, recording)).ToList());
        string originalError = null;
        try
        {
            game.Run(maxTurns);
        }
        catch (Exception ex)
        {
            originalError = Error(ex);
        }

        var original = new string[game.Log.Count];
        string Original(int i) => original[i] ??= StructuralText.Of(game.Log[i]);
        List<string> differences = [];
        foreach (var (copy, replayer, logIndex, action) in recording.Copies)
        {
            var where = $"copy at action {action} (turn {copy.State.Turn}, {copy.State.Step})";
            string copyError = null;
            try
            {
                copy.Continue(maxTurns, throughTurn: copy.State.Turn + horizon);
            }
            catch (DivergedException diverged)
            {
                differences.Add($"{where}: {diverged.Message}");
                continue;
            }
            catch (Exception ex)
            {
                copyError = Error(ex);
            }

            var expected = original.Length - logIndex;
            var stoppedEarly = copyError is null && !copy.State.Over && copy.Log.Count < expected;
            var mismatch = Enumerable.Range(0, Math.Min(copy.Log.Count, expected)).Cast<int?>().FirstOrDefault(i => StructuralText.Of(copy.Log[i.Value]) != Original(logIndex + i.Value));
            if (mismatch is { } at)
                differences.Add($"{where}: event {at} after the copy differs\n  original: {Original(logIndex + at)}\n  copy:     {StructuralText.Of(copy.Log[at])}");
            else if (stoppedEarly)
            {
                // Stopped between turns: what the original did next is begin a turn (or end the game at its turn limit), save for what is
                // done as a turn is skipped ("if you would begin your turn while this artifact is tapped, you may skip that turn instead. if
                // you do, untap this artifact"), before any other step.
                if (game.Log.Skip(logIndex + copy.Log.Count).First(x => x is TurnBegan or GameEnded or StepBegan) is StepBegan)
                    differences.Add($"{where}: the copy stopped where the original went on with {Original(logIndex + copy.Log.Count)}");
            }
            else if (copyError != originalError)
                differences.Add($"{where}: the original {(originalError is null ? "finished" : "threw " + originalError)}; the copy {(copyError is null ? "finished" : "threw " + copyError)}");
            else if (copy.Log.Count != expected)
                differences.Add($"{where}: the original had {expected} events after the copy, the copy {copy.Log.Count}");
            else if (replayer.Unasked > 0)
                differences.Add($"{where}: the copy ended with {replayer.Unasked} of the original's decisions not yet asked");
            else if (StructuralText.Of(copy.State) is var copyState && StructuralText.Of(game.State) is var originalState && copyState != originalState)
                differences.Add($"{where}: same events, but the final states differ\n  {FirstDifference(originalState, copyState)}");
        }
        return new Result(recording.Decisions.Count, recording.Copies.Count, differences, originalError);
    }

    /// <summary>An error by its type and what it says up to the first ';': a runaway turn goes on with a summary of the game's log, and a copy's log starts at the copy.</summary>
    static string Error(Exception ex) => $"{ex.GetType().Name}: {ex.Message.Split(';')[0]}";

    static string FirstDifference(string a, string b)
    {
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i])
            i++;
        var from = Math.Max(0, i - 120);
        return $"original …{a[from..Math.Min(a.Length, i + 120)]}…\n  copy     …{b[from..Math.Min(b.Length, i + 120)]}…";
    }

    sealed class Recording(Func<int, bool> copyAt)
    {
        public readonly List<(string Decision, DecisionResponse Response)> Decisions = [];
        public readonly List<(Game Copy, Replayer Replayer, int LogIndex, int Action)> Copies = [];
        public int Actions;
        public Func<int, bool> CopyAt { get; } = copyAt;
    }

    /// <summary>Passes each decision to the real agent and writes it down; at the action choices picked, copies the game first.</summary>
    sealed class Recorder(IDecisionMaker inner, Recording recording) : IGameDecisionMaker
    {
        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction && recording.CopyAt(recording.Actions++))
            {
                var replayer = new Replayer(recording, recording.Decisions.Count);
                var copy = game.Copy(Enumerable.Repeat<IDecisionMaker>(replayer, game.State.Players.Length).ToList());
                recording.Copies.Add((copy, replayer, game.Log.Count, recording.Actions - 1));
            }
            var response = inner is IGameDecisionMaker withGame ? withGame.Decide(game, decision) : inner.Decide(game.State, decision);
            recording.Decisions.Add((StructuralText.Of(decision), response));
            return response;
        }

        public DecisionResponse Decide(GameState state, Decision decision) =>
            throw new InvalidOperationException("The game hands a recorder the game, not just its state.");
    }

    /// <summary>Gives a copy the original's choices from where it was copied, checking that each decision asked is the one the original was asked.</summary>
    sealed class Replayer(Recording recording, int start) : IDecisionMaker
    {
        readonly int _start = start;
        int _next = start;

        public int Unasked => recording.Decisions.Count - _next;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var asked = StructuralText.Of(decision);
            if (_next >= recording.Decisions.Count)
                throw new DivergedException($"the copy asked a decision the original never did: {asked}");
            var (expected, response) = recording.Decisions[_next];
            if (asked != expected)
                throw new DivergedException($"decision {_next - _start} after the copy differs\n  original: {expected}\n  copy:     {asked}");
            _next++;
            return response;
        }
    }

    sealed class DivergedException(string message) : Exception(message);
}
