using System.Collections.Concurrent;
using System.Diagnostics;
using MTGDuel.Server.Views;
using MTGEngine.Core;

namespace MTGDuel.Server.Play;

/// <summary>Thrown out of a seat's decision to end the game there: a concession, a clock run out, the match closed.</summary>
public sealed class GameAbandoned(int loserSeat, string reason) : Exception(reason)
{
    public int LoserSeat { get; } = loserSeat;
}

/// <summary>Thrown out of a human seat's decision in a debug match to take the game back to before their last action (Ctrl+Z).</summary>
public sealed class GameRewound() : Exception("rewound");

/// <summary>
/// A player at the table for the whole match (its <see cref="Index"/> is fixed, while its engine <see cref="PlayerId"/>
/// follows the turn order of each game). The engine asks it for decisions; it lets the match publish the game to
/// the humans first, runs its clock while it decides, and has the decision logged.
/// </summary>
public abstract class Seat(int index, string name) : IGameDecisionMaker
{
    public int Index { get; } = index;
    public string Name { get; } = name;
    public ChessClock Clock { get; set; }
    public abstract bool IsHuman { get; }
    internal Match Match { get; set; }

    public DecisionResponse Decide(GameState state, Decision decision) => throw new InvalidOperationException("A seat is asked with the game.");

    public DecisionResponse Decide(Game game, Decision decision)
    {
        // Replaying a rewound game: the answer given before, without asking or showing anyone.
        if (Match.Replayed(game, this, decision, out var replayed, out var wasAutomatic))
        {
            Match.AfterDecision(game, this, decision, replayed, 0, wasAutomatic, replayed: true);
            return replayed;
        }
        Match.BeforeDecision(game, this, decision);
        var watch = Stopwatch.StartNew();
        var (response, automatic) = Choose(game, decision);
        watch.Stop();
        Match.AfterDecision(game, this, decision, response, watch.ElapsedMilliseconds, automatic);
        return response;
    }

    protected abstract (DecisionResponse Response, bool Automatic) Choose(Game game, Decision decision);
}

/// <summary>A bot: the agent decides, with the game itself when it looks ahead.</summary>
/// <param name="idle">With it, the bot's close choices are played out only while its opponent, a person, is thinking: what makes the bot that guesses their plays.</param>
public sealed class BotSeat(int index, string name, Func<IDecisionMaker> create, string spec, Func<IDecisionMaker> idle = null) : Seat(index, name)
{
    // Each search sets a new list, so a list that's still the one from before means this decision wasn't searched.
    object Searched() => _agent switch
    {
        MTGEngine.Agents.Search.SearchAgent s => s.LastSearch,
        MTGEngine.Agents.Search.TreeSearchAgent t => t.LastSearch,
        _ => null,
    };

    IDecisionMaker _agent;
    public string Spec { get; } = spec;
    public override bool IsHuman => false;

    /// <summary>A fresh agent for each game, so nothing it learned carries over.</summary>
    public void NewGame()
    {
        GameOver();
        _agent = create();
        if (idle is not null && _agent is MTGEngine.Agents.Search.SearchAgent search)
            search.Idle = new(Seen, Math.Max(1, Environment.ProcessorCount - 4));
    }

    /// <summary>A position as this seat may see it, by what a browser at it would be sent.</summary>
    static string Seen(GameState state, PlayerId player) =>
        System.Text.Json.JsonSerializer.Serialize(ViewProjector.Project(state, player, new("", 0, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>())));

    /// <summary>The longest it thinks ahead over one choice of the player's: a page left open doesn't keep the computer busy.</summary>
    static readonly TimeSpan _longest = TimeSpan.FromSeconds(60);

    CancellationTokenSource _thinking;

    /// <summary>What was played out ahead in this game, for the tests; null where the bot doesn't think ahead.</summary>
    public MTGEngine.Agents.Search.IdlePlayouts Idle => (_agent as MTGEngine.Agents.Search.SearchAgent)?.Idle;

    /// <summary>What went wrong thinking ahead last, if anything: the bot plays on without.</summary>
    public string ThinkingError { get; private set; }

    /// <summary>The opponent has been asked for an action: until this seat is asked for something, its close choices to come are played out (<see cref="MTGEngine.Agents.Search.SearchAgent.ThinkAhead"/>). Called on the game's thread.</summary>
    public void ThinkWhile(Game game, ChooseAction asked)
    {
        StopThinking();
        if (idle is null || _agent is not MTGEngine.Agents.Search.SearchAgent { Idle: not null } bot || !game.CanCopy)
            return;
        var copy = game.Copy([.. game.State.Players.Select(_ => (IDecisionMaker)new MTGEngine.Agents.PassiveAgent())]);
        var thinking = _thinking = new CancellationTokenSource(_longest);
        new Thread(() =>
        {
            try
            {
                bot.ThinkAhead(copy, asked, () => (MTGEngine.Agents.Search.SearchAgent)create(), () => (MTGEngine.Agents.Search.SearchAgent)idle(), thinking.Token);
            }
            // (Only a head start: whatever goes wrong with it, the game itself goes on.)
            catch (Exception ex)
            {
                ThinkingError = ex.ToString();
            }
        }, 64 << 20) { IsBackground = true, Name = "thinking ahead", Priority = ThreadPriority.BelowNormal }.Start();
    }

    /// <summary>The game is over: nothing of it is thought of any more.</summary>
    public void GameOver()
    {
        StopThinking();
        Idle?.Close();
    }

    /// <summary>Stops thinking ahead: nothing more is begun. (Playouts under way are seen through, behind everything else: the player will often be asked again before the bot comes to that choice.)</summary>
    public void StopThinking() => Interlocked.Exchange(ref _thinking, null)?.Cancel();

    /// <summary>What a searching bot weighed for its last decision, best first; null when it didn't search for it.</summary>
    public IReadOnlyList<PlanScore> LastPlans { get; private set; }

    protected override (DecisionResponse, bool) Choose(Game game, Decision decision)
    {
        StopThinking();
        Clock?.Start();
        try
        {
            var before = Searched();
            var response = _agent is IGameDecisionMaker withGame ? withGame.Decide(game, decision) : _agent.Decide(game.State, decision);
            var after = Searched();
            LastPlans = ReferenceEquals(before, after) ? null : Scores(after);
            return (response ?? new DecisionResponse(), false);
        }
        finally
        {
            Clock?.Stop();
            if (Clock?.Expired == true)
                throw new GameAbandoned(Index, "ran out of time");
        }
    }

    /// <summary>The plans of the agent's last search, as <see cref="LastPlans"/> shows them (tree search's moves too: the tuples match by shape).</summary>
    static IReadOnlyList<PlanScore> Scores(object search) => search switch
    {
        IReadOnlyList<(string Plan, int Rollouts, double WinChance)> plans => plans.Select(x => new PlanScore(x.Plan, x.Rollouts, x.WinChance)).ToList(),
        _ => null,
    };
}

/// <summary>One plan a searching bot weighed: how many games it played out with it, and how many of those it won.</summary>
public sealed record PlanScore(string Plan, int Rollouts, double WinChance);

/// <summary>
/// A person in a browser. Priority they don't want (by their stops) is passed for them; anything else is sent as a
/// prompt and the game waits here, on its own thread, for the answer with the same sequence number.
/// </summary>
public sealed class HumanSeat(int index, string name) : Seat(index, name)
{
    readonly BlockingCollection<PromptAnswer> _answers = new();
    long _seq;
    volatile string _abandon;
    volatile int _loser = index;
    volatile bool _rewind;
    volatile Func<IDecisionMaker> _pilots;
    volatile IDecisionMaker _pilot;
    volatile bool _askAgain;

    public override bool IsHuman => true;
    public StopPolicy Stops { get; } = new();

    /// <summary>The prompt waiting for an answer, resent when the player reconnects.</summary>
    public PromptView Pending { get; private set; }

    /// <summary>Debug: see every hidden card.</summary>
    public bool RevealAll { get; set; }

    /// <summary>
    /// The player asked to change the order of triggers put on the stack in the default order: the ordering choices are
    /// asked of them (shown as the cards) until the next decision of another kind.
    /// </summary>
    public volatile bool AskOrder;

    public void Answer(PromptAnswer answer) => _answers.Add(answer);

    /// <summary>Fast mode: Ctrl pressed while nothing is asked of the player, who gets the next priority (<see cref="StopPolicy.RequestStop"/>).</summary>
    public void RequestStop()
    {
        if (Stops.Settings.FastMode && Pending is null)
            Stops.RequestStop();
    }

    /// <summary>Debug: takes the game back to before this seat's last action, at its next decision (or the one it's waiting on).</summary>
    /// <param name="askAgain">The decision it goes back to is the player's again, though their stops would pass it (they had stopped there with Ctrl).</param>
    public void Rewind(bool askAgain = false)
    {
        _askAgain = askAgain;
        _rewind = true;
        _answers.Add(null);
    }

    /// <summary>Ends the game at this seat's next decision (or the one it's waiting on): a concession, or the match being closed.</summary>
    /// <param name="loser">Who loses it, if it isn't this seat.</param>
    public void Abandon(string reason, int? loser = null)
    {
        _loser = loser ?? Index;
        _abandon = reason;
        _answers.Add(null);
    }

    /// <summary>Whether a bot is sitting in for the player.</summary>
    public bool Piloted => _pilot is not null;

    /// <summary>How long (ms) the screen holds after each move while a bot sits in; null: as long as it does otherwise.</summary>
    public int? PilotPause { get; set; }

    /// <summary>Has a bot answer for the player from now on, also what is being asked just now; or with null the player answers again, from the next thing asked.</summary>
    public void Pilot(Func<IDecisionMaker> create)
    {
        lock (_answers)
            (_pilots, _pilot) = (create, create?.Invoke());
        _answers.Add(null);
    }

    /// <summary>A fresh bot for each game, if one is sitting in, as in a seat of its own.</summary>
    internal void NewGame()
    {
        lock (_answers)
            _pilot = _pilots?.Invoke();
    }

    /// <summary>
    /// What the bot sitting in answers, or null if the player took over while it thought. A pass counts as made for the player, so that
    /// taking a step back afterwards goes to the last thing the bot did.
    /// </summary>
    (DecisionResponse, bool)? Piloting(Game game, Decision decision)
    {
        if (_pilot is not { } pilot)
            return null;
        var response = (pilot is IGameDecisionMaker withGame ? withGame.Decide(game, decision) : pilot.Decide(game.State, decision)) ?? new DecisionResponse();
        if (_pilot is null)
            return null;
        var action = (decision as ChooseAction)?.Options.ElementAtOrDefault(response.Index);
        if (action is not null)
            Stops.Answered(game.State, action);
        return (response, action is PassPriority);
    }

    public const string Left = "left the match";

    /// <summary>Another game of the match: the last one's concession is done with. Who has left the match stays gone.</summary>
    public void Begin()
    {
        if (_abandon != Left)
            _abandon = null;
    }

    protected override (DecisionResponse, bool) Choose(Game game, Decision decision)
    {
        var state = game.State;
        if (_abandon is { } early)
            throw new GameAbandoned(_loser, early);
        if (_rewind)
        {
            _rewind = false;
            Stops.Rewound();
            throw new GameRewound();
        }
        var askAgain = _askAgain;
        _askAgain = false;
        if (Piloting(game, decision) is { } made)
            return made;
        // Triggers that triggered together go on the stack in the default order; the player may change it afterwards
        // ("Change stack resolution order", Match.Reorder), which asks again here.
        var ordered = false;
        if (decision is ChooseOne { Prompt: Game.TriggerOrderPrompt })
        {
            if (!AskOrder)
                return (DecisionResponse.Choose(0), true);
        }
        else
            (ordered, AskOrder) = (AskOrder, false);
        // (Not while triggers just ordered by default may be ordered again, nor just after they were ordered by hand: the player
        // is shown them first.)
        if (decision is ChooseAction { Paying: null } action && Stops.AutoPass(state, action) && !askAgain && !ordered && (Stops.SkipsReorder || !Match.CanReorder(game)))
        {
            Stops.Answered(state, new PassPriority());
            return (DecisionResponse.Choose(action.Options.FindIndex(x => x is PassPriority)), true);
        }
        // An attack settled ahead: none (passing the turn), or every creature that can (A in the first main phase).
        if (decision is ChooseAttackers attack && !askAgain && Stops.Attack(state, attack) is { } all)
            return (DecisionResponse.Of(all ? attack.Candidates : []), true);
        // Ward on what the player chose to target: they're only asked when they can pay, so it's paid for them (with the
        // usual automatic mana) rather than asking a question whose answer is all but always yes.
        if (decision is YesNo { Ward: true })
            return (new DecisionResponse(Yes: true), true);
        // One option is no choice: a modal spell whose other modes have nothing to target ("counter target spell" with
        // none on the stack) has its one possible mode chosen.
        if (decision is ChooseOne { Options.Count: 1, AnyName: null })
            return (DecisionResponse.Choose(0), true);
        if (decision is ChooseBlockers { LegalBlocks.Count: 0 })
            return (new DecisionResponse(Blocks: []), true);
        // A choice with only one answer (the lone attacking creature a trigger must target, every card when all must be
        // chosen) is made for the player. One they may back out of (a spell they're casting) only where the card says
        // whose it must be ("enchant creature you control" with one creature): otherwise it's still theirs to cancel.
        if (decision is ChooseTargets forced && TargetWording.AutoPick(state, forced))
            return (DecisionResponse.Of(forced.Candidates), true);

        var prompt = Prompts.ToPrompt(Interlocked.Increment(ref _seq), state, decision);
        // A spell one land short of castable: a click on it plays the land, then casts it.
        if (decision is ChooseAction priority && LandAssist.Options(game, priority) is { Count: > 0 } assisted)
            prompt = prompt with { Actions = [.. prompt.Actions, .. assisted] };
        if (Match.CanReorder(game))
            prompt = prompt with { Reorder = true };
        if (Match.CanUndo(this))
            prompt = prompt with { Undo = true };
        Pending = prompt;
        Match.SendPrompt(this, prompt);
        if (decision is ChooseAction { Paying: null } thinkingOver)
            Match.ThinkWhile(game, thinkingOver);
        Clock?.Start();
        try
        {
            while (true)
            {
                var wait = Clock is null ? Timeout.Infinite : (int)Math.Clamp(Clock.RemainingMs, 0, int.MaxValue);
                if (!_answers.TryTake(out var answer, wait))
                    throw new GameAbandoned(Index, "ran out of time");
                if (_abandon is { } reason)
                    throw new GameAbandoned(_loser, reason);
                if (_rewind)
                {
                    _rewind = false;
                    Stops.Rewound();
                    throw new GameRewound();
                }
                if (Piloting(game, decision) is { } answered)
                    return answered;
                if (answer is null || answer.Seq != prompt.Seq)
                    continue;
                var response = Prompts.ToResponse(decision, answer);
                // Blocks the rules don't allow are asked for again, with the reason: the engine would drop them without a word.
                if (decision is ChooseBlockers && response.Blocks is { Count: > 0 } blocks && Prompts.BlocksWarning(game, blocks) is { } warning)
                {
                    prompt = Prompts.ToPrompt(Interlocked.Increment(ref _seq), state, decision);
                    prompt = prompt with { Text = $"{prompt.Text}. Not allowed: {warning}", Warning = warning, Declared = answer.Blocks };
                    Pending = prompt;
                    Match.SendPrompt(this, prompt);
                    continue;
                }
                if (decision is ChooseTargets several && TargetWording.Refused(state, several, response.Targets) is { } alike)
                {
                    prompt = Prompts.ToPrompt(Interlocked.Increment(ref _seq), state, decision);
                    prompt = prompt with { Text = $"{prompt.Text}. Not allowed: {alike}", Warning = alike };
                    Pending = prompt;
                    Match.SendPrompt(this, prompt);
                    continue;
                }
                // (Mana tapped while a spell is being paid for isn't an action of its own: the priority kept for the spell stays kept.)
                if (decision is ChooseAction { Paying: null } choose)
                    Stops.Answered(state, choose.Options[response.Index], answer.Hold);
                else if (answer.Hold && decision is (ChooseAttackers or ChooseBlockers))
                    Stops.HoldCombat(state.Turn);
                else if (answer.Hold)
                    Stops.Hold();
                return (response, false);
            }
        }
        finally
        {
            Clock?.Stop();
            Pending = null;
            Match.SendPrompt(this, null);
        }
    }
}
