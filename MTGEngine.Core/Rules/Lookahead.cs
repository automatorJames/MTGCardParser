using System.Reflection;

namespace MTGEngine.Core;

/// <summary>
/// An agent that is handed the game itself rather than only its state, so that it can copy the game where it stands
/// (<see cref="Game.Copy"/>) and play the copies on to see where each choice leads.
/// </summary>
public interface IGameDecisionMaker : IDecisionMaker
{
    DecisionResponse Decide(Game game, Decision decision);
}

/// <summary>
/// Copying a game in progress, for an agent to look ahead: at a <see cref="ChooseAction"/>, the one point where the
/// rules are between steps of their own (nothing is resolving or being cast), the game copies itself and the copy plays
/// on from the same decision with its own agents, leaving the original untouched.
/// <para>
/// A copy is the game's every field: the immutable <see cref="GameState"/> is shared, and the engine's own bookkeeping
/// (the turn's steps, extra turns, what was chosen as the running effect resolved, the random stream) is copied, so a
/// copy given the same random stream and the same choices plays exactly as the original does. A field the copy can't
/// classify stops the copy with its name, so a field added to the engine is either copied or noticed, never shared
/// between a game and its copies by accident.
/// </para>
/// </summary>
public sealed partial class Game
{
    /// <summary>Where priority stood when a player was asked for an action: whose it is, the passes in succession before it, and the actions offered.</summary>
    sealed record PriorityPoint(PlayerId Player, int Passes, int Stalls, int InGame, ImmutableList<LegalAction> Actions);

    /// <summary>Set while a player is choosing an action: the point a copy of the game resumes from.</summary>
    PriorityPoint _priorityPoint;

    /// <summary>Whether the game can be copied now: a player is choosing an action.</summary>
    public bool CanCopy => _priorityPoint is not null;

    /// <summary>The game as a player last had priority (a copy that is only copied from), for an agent asked for something while a spell or ability resolves or is cast (<see cref="Remember"/>).</summary>
    Game _since;
    bool _remembers;
    readonly List<(Decision Asked, DecisionResponse Answer)> _answered = [];

    /// <summary>From here on the game keeps a copy of itself each time a player has priority, and what everyone answered since. (A copy of the game forgets it, and is told again by an agent that wants it.)</summary>
    public void Remember()
    {
        if (_remembers)
            return;
        _remembers = true;
        KeepPoint();
    }

    void KeepPoint()
    {
        if (!_remembers || _priorityPoint is null)
            return;
        _since = Copy(_agents);
        _answered.Clear();
    }

    /// <summary>
    /// The way to what is asked now: the game as a player last had priority, and every question since with its answer, that player's action first. Null where the game doesn't
    /// <see cref="Remember"/>. A copy of <c>From</c> given these answers comes to the same question; it holds the actual cards, so an agent looking ahead has them dealt again
    /// (<see cref="HiddenInformation.Redeal"/> with the state now, for what has been seen on the way).
    /// </summary>
    public (Game From, IReadOnlyList<(Decision Asked, DecisionResponse Answer)> Answers)? Way => _since is null ? null : (_since, [.. _answered]);

    /// <summary>What is random from here on is drawn from another stream: a copy brought to where the game stands on the game's own stream isn't to go on with it.</summary>
    public void Reseed(int seed) => _rngField.SetValue(this, new GameRandom(seed));

    /// <summary>
    /// A copy of the game as it stands, a player choosing an action, to be played on with <see cref="Continue"/> by
    /// <paramref name="agents"/> (one per player, the one choosing first asked again for the same decision). With no
    /// <paramref name="seed"/> the copy draws the same random numbers the original would; with one it draws its own.
    /// <paramref name="state"/> starts the copy from another state of the same game, such as one with the hidden cards
    /// dealt again (<see cref="HiddenInformation.Redeal"/>). The copy's log starts empty.
    /// </summary>
    public Game Copy(IReadOnlyList<IDecisionMaker> agents, int? seed = null, GameState state = null)
    {
        if (_priorityPoint is null)
            throw new InvalidOperationException("A game is copied only while a player is choosing an action (a ChooseAction decision).");
        if (agents.Count != _agents.Length)
            throw new ArgumentException($"A copy needs an agent for each of the {_agents.Length} players.");

        var copy = (Game)MemberwiseClone();
        foreach (var (field, copier) in _copiers.Value)
        {
            var value = field.GetValue(this);
            if (value is not null && copier is not null)
                field.SetValue(copy, copier(value));
        }
        _agentsField.SetValue(copy, agents.ToArray());
        _rngField.SetValue(copy, seed is { } fresh ? new GameRandom(fresh) : Rng.Copy());
        if (state is not null)
            copy.State = state;
        copy._remembers = false;
        copy._answered.Clear();
        return copy;
    }

    /// <summary>
    /// Plays a copy on from where it was copied: the player choosing is asked again, and the game goes on until it ends,
    /// reaches <paramref name="maxTurns"/> (ending it, as <see cref="Run"/> does) or, with <paramref name="throughTurn"/>,
    /// until that turn is over (the game left as it stands, not ended); with <paramref name="pastSkips"/>, a turn further
    /// when a player's "skip your next turn" is still waiting then. Only a copy continues, and only once.
    /// </summary>
    public void Continue(int maxTurns = 100, int? throughTurn = null, bool pastSkips = false)
    {
        var point = _priorityPoint ?? throw new InvalidOperationException("Only a copy made while a player was choosing an action continues, and only once.");
        _priorityPoint = null;
        // The decision asked again was counted when the original asked it.
        _decisionsThisTurn--;
        Priority(point);
        if (_turnSteps is not null)
            PlaySteps(_stepIndex + 1);
        RunTurns(maxTurns, throughTurn, pastSkips);
    }

    static readonly FieldInfo[] _fields = typeof(Game).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    static readonly FieldInfo _agentsField = _fields.Single(x => x.Name == nameof(_agents));
    static readonly FieldInfo _rngField = _fields.Single(x => x.FieldType == typeof(GameRandom));

    /// <summary>Each field's copier: null where the value is shared (values, immutable things), else what makes the copy its own.</summary>
    static readonly Lazy<(FieldInfo Field, Func<object, object> Copier)[]> _copiers = new(() =>
        _fields.Where(x => x != _agentsField && x != _rngField).Select(x => (x, CopierFor(x))).ToArray());

    static Func<object, object> CopierFor(FieldInfo field)
    {
        // The whole game's history stays with the original; a copy's log is what the copy did.
        if (field.Name == nameof(_log))
            return _ => new List<GameEvent>();
        var type = field.FieldType;
        // A function the host gave (the card a name names) holds no game state: shared.
        if (typeof(Delegate).IsAssignableFrom(type))
            return null;
        // (What the original keeps of its last priority point is its own.)
        if (type == typeof(Game))
            return _ => null;
        // (Which state was last found to have nothing left to do: answers hold for whoever has the state.)
        if (type == typeof(StateAnswers))
            return null;
        if (type.IsValueType || type == typeof(string) || type.Namespace == "System.Collections.Immutable" || IsRecord(type))
            return null;
        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            var name = definition == typeof(List<>) ? nameof(CopyList)
                : definition == typeof(HashSet<>) ? nameof(CopySet)
                : definition == typeof(Dictionary<,>) ? nameof(CopyDictionary)
                : definition == typeof(Queue<>) ? nameof(CopyQueue)
                : definition == typeof(Stack<>) ? nameof(CopyStack)
                : null;
            if (name is not null)
                return typeof(Game).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(type.GetGenericArguments()).CreateDelegate<Func<object, object>>();
        }
        throw new NotSupportedException($"Game.{field.Name} ({type.Name}): copying a game doesn't know whether to share or copy this field. Keep game state in GameState, or teach Game.CopierFor this field's type.");
    }

    /// <summary>A record: immutable by this engine's convention, so shared.</summary>
    static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null;

    static object CopyList<T>(object list) => new List<T>((List<T>)list);

    static object CopySet<T>(object set) => new HashSet<T>((HashSet<T>)set, ((HashSet<T>)set).Comparer);

    static object CopyDictionary<TKey, TValue>(object dictionary) where TKey : notnull =>
        new Dictionary<TKey, TValue>((Dictionary<TKey, TValue>)dictionary, ((Dictionary<TKey, TValue>)dictionary).Comparer);

    static object CopyQueue<T>(object queue) => new Queue<T>((Queue<T>)queue);

    /// <summary>(A stack lists its newest first, and is made with the last listed on top.)</summary>
    static object CopyStack<T>(object stack) => new Stack<T>(((Stack<T>)stack).Reverse());
}
