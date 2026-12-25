using System.Reflection;
using System.Runtime.Loader;
using MTGEngine.Agents.Search;
using MTGEngine.Core;
using Told = (int Action, System.Collections.Immutable.ImmutableHashSet<MTGEngine.Core.ObjectId> Attackers, System.Collections.Immutable.ImmutableList<(MTGEngine.Core.ObjectId Blocker, MTGEngine.Core.ObjectId Attacker)> Blocks,
    System.Collections.Immutable.ImmutableList<MTGEngine.Core.TargetRef> Targets, int? Mode, string ModeText, (int At, string Prompt, MTGEngine.Core.DecisionResponse Response)? Answer);

namespace ConsoleUtility;

/// <summary>
/// The bots of another build, to play against this one's (the arena's <c>build=PATH</c>): what a change made that no setting turns off is worth. Its
/// <c>MTGEngine.Agents.dll</c> is loaded beside this build's, with static caches of its own, and the program that lies in the folder with it makes its agents, by the same
/// settings (it knows their switches, and calls nothing they haven't got); where there is none, a second copy of this program's own code does. All else is shared, the engine above all: both bots see the same game, and play by this build's rules and what this build's engine tells them. So it
/// works only while the engine and what this program calls have kept every member the other build uses; one that's gone is an error where it's first called.
/// </summary>
sealed class OtherBuild : AssemblyLoadContext
{
    public const string File = "MTGEngine.Agents.dll";

    /// <summary>The program built with them.</summary>
    public const string Program = "ConsoleUtility.dll";

    static readonly Dictionary<string, OtherBuild> Loaded = [];

    readonly string _agents;

    /// <summary>What makes its agents: its own program's <see cref="ArenaCommands.Maker"/>, or a copy of this one's.</summary>
    readonly MethodInfo _maker;

    /// <summary>What an agent of its counted: searched decisions, seconds, rollouts, failed ones; null for one that doesn't search.</summary>
    readonly Func<IDecisionMaker, (int Searched, double Seconds, int Rollouts, int Failed)?> _counted;

    /// <summary>For the choice-by-choice comparison: see <see cref="ArenaCommands.Counting"/> and <see cref="ArenaCommands.LastPlan"/>.</summary>
    readonly Func<IDecisionMaker, Action<int>> _counting;
    readonly Func<IDecisionMaker, Told?> _lastPlan;

    /// <summary>Which build it is: the version its agents were made with, and the file's own id.</summary>
    public string Version { get; }

    OtherBuild(string agents) : base(agents)
    {
        _agents = agents;
        var assembly = LoadFromAssemblyPath(agents);
        Version = $"{assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion} {assembly.ManifestModule.ModuleVersionId:N}";
        var program = Path.Combine(Path.GetDirectoryName(agents), Program);
        var arena = LoadFromAssemblyPath(System.IO.File.Exists(program) ? program : typeof(OtherBuild).Assembly.Location).GetType(typeof(ArenaCommands).FullName, true);
        if (arena.GetMethod(nameof(ArenaCommands.LastPlan)) is null)
            throw new ArgumentException($"{program} is from before build=. Without it there, this program makes that build's agents.");
        _maker = arena.GetMethod(nameof(ArenaCommands.Maker));
        _counted = arena.GetMethod(nameof(ArenaCommands.Counted)).CreateDelegate<Func<IDecisionMaker, (int, double, int, int)?>>();
        _counting = arena.GetMethod(nameof(ArenaCommands.Counting)).CreateDelegate<Func<IDecisionMaker, Action<int>>>();
        _lastPlan = arena.GetMethod(nameof(ArenaCommands.LastPlan)).CreateDelegate<Func<IDecisionMaker, Told?>>();
    }

    protected override Assembly Load(AssemblyName name) => name.Name == Path.GetFileNameWithoutExtension(File) ? LoadFromAssemblyPath(_agents) : null;

    /// <summary>The build in <paramref name="folder"/>, or on another box the one sent along by that name (<see cref="Bundled"/>).</summary>
    public static OtherBuild At(string folder)
    {
        var path = Path.GetFullPath(System.IO.File.Exists(Bundled(folder)) ? Bundled(folder) : Path.Combine(folder, File));
        if (!System.IO.File.Exists(path))
            throw new FileNotFoundException($"build={folder}: no {File} there.");
        lock (Loaded)
            return Loaded.TryGetValue(path, out var known) ? known : Loaded[path] = new(path);
    }

    /// <summary>Where a bundle for another box has it (<see cref="ArenaWorkers"/>).</summary>
    public static string Bundled(string folder, string file = File) => $"builds/{string.Concat(folder.Select(x => char.IsLetterOrDigit(x) ? x : '_'))}/{file}";

    /// <summary>See <see cref="ArenaCommands.Maker"/>.</summary>
    public Func<string, (Func<int, IDecisionMaker> Create, Dictionary<string, object> Shown, Func<List<string>> Unasked)> Maker(string rulesPath, List<string> settings) =>
        (Func<string, (Func<int, IDecisionMaker>, Dictionary<string, object>, Func<List<string>>)>)_maker.Invoke(null, [rulesPath, settings]);

    /// <summary>What an agent of another build counted; null for one of this build, or that doesn't search.</summary>
    public static (int Searched, double Seconds, int Rollouts, int Failed)? Counted(IDecisionMaker agent) => GetLoadContext(agent.GetType().Assembly) is OtherBuild other ? other._counted(agent) : null;

    /// <summary>A searching agent of another build as the comparison asks it; null for another agent.</summary>
    public static ComparedChoices.Bot Asked(IDecisionMaker agent) =>
        agent is IGameDecisionMaker bot && GetLoadContext(agent.GetType().Assembly) is OtherBuild other && other._counting(agent) is { } count
            ? new(bot, count, () => other._lastPlan(agent) is { } x
                ? new Plan(x.Action, x.Attackers, x.Blocks, x.Targets, x.Mode, x.ModeText, x.Answer is { } y ? new PlanAnswer(y.At, y.Prompt, y.Response) : null) : null)
            : null;
}
