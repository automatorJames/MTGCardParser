using MTGDuel.Server.Decks;
using System.Globalization;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Bots;

/// <summary>A setting an agent kind takes, for the setup screen: its key, label, default and kind ("int", "real", "bool").</summary>
public sealed record BotSetting(string Key, string Label, string Type, object Default, string Help = null);

/// <summary>An agent the setup screen offers.</summary>
public sealed record BotKind(string Kind, string Label, string Description, IReadOnlyList<BotSetting> Settings);

/// <summary>Which agent and with what settings (keys as <see cref="BotKind.Settings"/> list them; missing ones take their defaults).</summary>
public sealed record BotSpec(string Kind, Dictionary<string, string> Settings = null)
{
    public override string ToString() => Settings is not { Count: > 0 } ? Kind : $"{Kind},{string.Join(",", Settings.Select(x => $"{x.Key}={x.Value}"))}";
}

/// <summary>
/// Builds the agents a bot seat plays with, the way the arena configures them (ConsoleUtility's ArenaCommands), so a
/// game here is a game the bots are tuned on. Searching bots play fair: they guess the human's deck from the format's
/// playable lists instead of being told it.
/// </summary>
public static class BotFactory
{
    /// <summary>How many rollouts the trained policy's word on a plan counts for in the search bot (<c>policy</c> in a bot's settings; 0 leaves it out). 0 until it has won a match; the match played it at 24.</summary>
    public const int PolicyWorth = 0;

    /// <summary>
    /// How the search bot plays its close choices out (<see cref="StrongChoice"/>) unless a setting says otherwise (<c>closedeals=0</c>: not at all): the form that won 57.2% of 600 games among the
    /// Duskmourn draft decks (BOT-MODEL.md), and no longer than 5 seconds a choice.
    /// </summary>
    static readonly IReadOnlyDictionary<string, string> Close = new Dictionary<string, string>
    {
        ["closedeals"] = "8", ["closewithin"] = "0.04", ["closeplans"] = "4", ["closeturns"] = "2", ["closerolls"] = "8", ["closeweight"] = "0.4", ["closeplain"] = "1", ["closeseconds"] = "5",
    };

    /// <summary>Whether a bot plays its close choices out only while its opponent is thinking (<c>closeidle</c>, on unless 0), where that is a person (<see cref="Play.BotSeat"/>).</summary>
    public static bool OnlyWhileIdle(BotSpec spec) =>
        spec.Kind == "search" && !(spec.Settings?.GetValueOrDefault("closeidle") is { } given && double.TryParse(given, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && x == 0);

    static readonly BotSetting[] Heuristic =
    [
        new("instants", "Chance to hold instants", "real", 0.25),
        new("abilities", "Chance to use abilities", "real", 0.08),
        new("extra", "Chance of an extra attacker", "real", 0.1),
        new("mulligan", "Mulligans bad hands", "bool", true),
    ];

    static readonly BotSetting[] Search =
    [
        new("rollouts", "Rollouts per decision", "int", 64),
        new("horizon", "Horizon (turns)", "int", 2),
        new("threads", "Threads (0: all cores)", "int", 0),
        new("closedeals", "Close choices played out (deals, 0: off)", "int", int.Parse(Close["closedeals"])),
        new("closeidle", "Close choices played out only while you think (0: on its own time too)", "int", 1),
        new("closeseconds", "Seconds for a close choice at most, on its own time", "real", double.Parse(Close["closeseconds"], CultureInfo.InvariantCulture)),
        .. PolicyWorth > 0 ? [new("policy", "Trained advice (worth so many rollouts, 0: none)", "int", PolicyWorth)] : Array.Empty<BotSetting>(),
    ];

    public static readonly IReadOnlyList<BotKind> Kinds =
    [
        new("search", "Search", "Plays each option out many times with the heuristic bot and picks the best. The strongest bot at interactive speed.", [.. Search, .. Heuristic]),
        new("tree", "Tree search", "Information-set Monte Carlo tree search over the heuristic bot. Note: it deals your hidden cards from your actual decklist (it has no deck model yet), a mild cheat.", [new("iterations", "Iterations", "int", 48), new("horizon", "Horizon (turns)", "int", 1), new("explore", "Exploration", "real", 0.5), .. Heuristic]),
        new("heuristic", "Heuristic", "Rule-of-thumb play: curve out, attack when it's good, remove threats. Instant.", Heuristic),
        new("random", "Random", "Picks among legal actions at random.", []),
    ];

    /// <summary>
    /// The lists a searching bot takes its opponent to be playing one of: the format's, or with none given those of the format whose
    /// lists hold the most of its own nonland cards (<paramref name="own"/>), three quarters of them at the least; else none.
    /// </summary>
    public static List<Deck> LikelyDecks(DeckCatalog catalog, string format, IEnumerable<string> own)
    {
        if (format is null)
        {
            var mine = own.Distinct(StringComparer.OrdinalIgnoreCase).Where(x => catalog.Definition(x) is { IsLand: false }).ToList();
            format = catalog.NetDecks.Where(x => x.Playable).GroupBy(x => x.Format)
                .Select(g => (Format: g.Key, Held: g.SelectMany(x => x.Main).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)))
                .Select(x => (x.Format, Share: mine.Count == 0 ? 0 : mine.Count(x.Held.Contains) / (double)mine.Count))
                .Where(x => x.Share >= 0.75).OrderByDescending(x => x.Share).Select(x => x.Format).FirstOrDefault();
        }
        return format is null ? [] : catalog.NetDecks.Where(x => x.Format == format && x.Playable).Select(x => new Deck(x.Archetype, catalog.Cards(x.Main))).ToList();
    }

    /// <summary>The learned judge published beside the server (<c>bot-models/judge.json</c> in the repository), or null.</summary>
    static readonly Lazy<PolicyModel> Learned = new(() => Path.Combine(AppContext.BaseDirectory, "judge.json") is var path && File.Exists(path) ? PolicyModel.Load(path) : null);

    /// <summary>The trained policy published beside the server (<c>bot-models/policy.json</c>) with the judge it was taught to hear (<c>bot-models/policy-judge.json</c>); null without both.</summary>
    static readonly Lazy<(PolicyModel Policy, PolicyModel Judge)?> Trained = new(() =>
    {
        var (policy, judge) = (Path.Combine(AppContext.BaseDirectory, "policy.json"), Path.Combine(AppContext.BaseDirectory, "policy-judge.json"));
        return File.Exists(policy) && File.Exists(judge) ? (PolicyModel.Load(policy), PolicyModel.Load(judge)) : null;
    });

    /// <summary>That policy for a match among these decks, or null where it or its judge doesn't know the cards (<see cref="JudgeFor"/>).</summary>
    public static IPolicy PolicyFor((PolicyModel Policy, PolicyModel Judge)? trained, IReadOnlyList<Deck> decks) =>
        trained is { } both && JudgeFor(both.Policy, decks) is not null && JudgeFor(both.Judge, decks) is not null ? new LearnedPolicy(both.Policy, both.Judge) : null;

    /// <summary>
    /// The second judge of close choices played out (<see cref="StrongChoice.Also"/>), published beside the server (<c>bot-models/close-judge.json</c>, trained on the Duskmourn draft decks); null without
    /// it, or with one this build can't read, and the evaluation then judges alone.
    /// </summary>
    static readonly Lazy<BoardEvaluator> CloseJudge = new(() => CloseJudgeAt(Path.Combine(AppContext.BaseDirectory, "close-judge.json")));

    public static BoardEvaluator CloseJudgeAt(string path)
    {
        try
        {
            return File.Exists(path) ? BoardEvaluator.Default.WithJson(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException or IOException)
        {
            Console.Error.WriteLine($"{path} can't be used, close choices are judged by the evaluation alone: {ex.Message}");
            return null;
        }
    }

    /// <summary>That judge for a match among these decks, or null where it doesn't know the cards, as <see cref="JudgeFor"/> has it.</summary>
    public static BoardEvaluator CloseJudgeFor(BoardEvaluator judge, IReadOnlyList<Deck> decks) => judge?.Cards is { } cards && Known(cards.Knows, decks) ? judge : null;

    /// <summary>
    /// The learned judge for a match among these decks, or null: one trained on a format's cards has nothing to say of another's, so nine in ten
    /// of the nonland cards in them must be ones it has seen played.
    /// </summary>
    public static PolicyModel JudgeFor(PolicyModel model, IReadOnlyList<Deck> decks) => model is not null && Known(model.Knows, decks) ? model : null;

    static bool Known(Func<string, bool> knows, IReadOnlyList<Deck> decks)
    {
        var cards = decks?.SelectMany(x => x.Cards).Where(x => !x.IsLand).Select(x => x.Name).Distinct().ToList() ?? [];
        return cards.Count > 0 && cards.Count(knows) >= 0.9 * cards.Count;
    }

    /// <summary>The agent for <paramref name="spec"/>; <paramref name="format"/>'s playable decks are what a search guesses the opponent's deck from.</summary>
    public static IDecisionMaker Create(BotSpec spec, int seed, IReadOnlyList<Deck> formatDecks)
    {
        var own = spec.Settings ?? [];
        double Real(string key, double fallback) => own.TryGetValue(key, out var v) && double.TryParse(v, CultureInfo.InvariantCulture, out var x) ? x : fallback;
        int Whole(string key, int fallback) => own.TryGetValue(key, out var v) && int.TryParse(v, out var x) ? x : fallback;
        bool Flag(string key, bool fallback) => own.TryGetValue(key, out var v) ? v is "1" or "true" or "True" : fallback;

        // (People: in the rollouts both sides fight as people do, two blockers on one attacker and even trades taken, by which the search judges its attacks.)
        var people = Flag("people", false);
        HeuristicAgent Heuristic(int s) => new(s, instantChance: Real("instants", 0.25), abilityChance: Real("abilities", 0.08), extraAttackerChance: Real("extra", 0.1), mulligan: Flag("mulligan", true), pairs: Flag("pairs", people), trades: Flag("trades", people), equips: Flag("equips", false), modes: Flag("modes", true), flow: Flag("flow", false), opens: Flag("opens", true), ambush: Flag("ambush", false), kills: Flag("kills", false));
        // A close-choice setting as given, or its default where it isn't or is no number (a field left empty on the setup screen).
        // (A bot with a time to keep to plays none out unless told to: one takes seconds.)
        string CloseSetting(string key) => own.TryGetValue(key, out var given) && double.TryParse(given, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            ? (key is "closeseconds" or "closewithin" or "closeweight" ? x : Math.Round(x)).ToString(CultureInfo.InvariantCulture)
            : key == "closedeals" && Real("seconds", 0) > 0 ? "0" : Close.GetValueOrDefault(key);
        // The bot's own decisions hold back as the search's candidates do; its rollouts stay quick.
        HeuristicAgent Restrained(int s) => new(s, instantChance: Real("instants", 0.25), abilityChance: Real("abilities", 0.08), extraAttackerChance: Real("extra", 0.1), mulligan: Flag("mulligan", true), restrain: true, kills: Flag("kills", false));
        var decks = formatDecks is { Count: > 0 } ? new DeckModel(formatDecks) : null;
        var threads = Whole("threads", 0);
        // judge=0.5: the learned judge's share where a rollout ends. Off until it has won a match.
        var share = Real("judge", 0);
        var judge = share > 0 ? JudgeFor(Learned.Value, formatDecks) : null;
        // policy=24: the trained policy's word on each plan, worth so many rollouts (0: as the bot was). Not together with judge=.
        var worth = judge is null ? Whole("policy", PolicyWorth) : 0;
        var policy = worth > 0 ? PolicyFor(Trained.Value, formatDecks) : null;
        return spec.Kind switch
        {
            "random" => new RandomAgent(seed),
            "heuristic" => Restrained(seed),
            "search" => SearchAgent.Playing(Restrained, new SearchOptions(
                Rollouts: Whole("rollouts", 64), Horizon: Whole("horizon", 2), Seed: seed, RolloutPolicy: Heuristic, Decks: decks,
                Parallelism: threads > 0 ? threads : null, HoldTricks: true, HoldInstants: true, Dwindling: Flag("dwindling", false), Arriving: Flag("arriving", true), Ganged: Flag("ganged", false), Partial: Flag("partial", false), Within: Flag("within", true), Fed: Flag("fed", true), PutOff: Flag("putoff", true), Tappers: Flag("tappers", true), Spare: Flag("spare", true), Order: Flag("order", true), Along: Flag("along", false), Lurks: Flag("lurks", true), Lends: Flag("lends", true), Midway: Flag("midway", true), Blocked: Flag("blocked", true), Finishes: Flag("finishes", true), Better: Flag("better", true), Lent: Flag("lent", true), Pumps: Flag("pumps", true), HeldAuras: Flag("heldauras", false), Opening: Flag("opening", true), Digs: Flag("digs", true), Unused: Flag("unused", true), Cycled: Flag("cycled", true), Landed: Flag("landed", true), Worn: Flag("worn", true), Hasty: Flag("hasty", false),
                Policy: judge is null ? policy : new LearnedPolicy(judge), PolicyWeight: policy is null ? 0 : worth, ValueWeight: judge is null ? 0 : share,
                // (closedeals=8 and the rest, as in the arena: a close choice is played out by good players first.)
                Seconds: Real("seconds", 0),
                Strong: StrongChoice.Read(CloseSetting, () => CloseJudgeFor(CloseJudge.Value, formatDecks)))),
            "tree" => new TreeSearchAgent(Heuristic(seed), new TreeSearchOptions(
                Iterations: Whole("iterations", 48), Horizon: Whole("horizon", 1), Exploration: Real("explore", 0.5), Seed: seed, RolloutPolicy: Heuristic)),
            _ => throw new ArgumentException($"Unknown bot {spec.Kind}: {string.Join(", ", Kinds.Select(x => x.Kind))}"),
        };
    }
}
