using System.Globalization;
using MTGEngine.Agents;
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
    static readonly BotSetting[] Heuristic =
    [
        new("instants", "Chance to hold instants", "real", 0.25),
        new("abilities", "Chance to use abilities", "real", 0.08),
        new("extra", "Chance of an extra attacker", "real", 0.1),
        new("mulligan", "Mulligans bad hands", "bool", true),
    ];

    static readonly BotSetting[] Search =
    [
        new("rollouts", "Rollouts per option", "int", 24),
        new("horizon", "Horizon (turns)", "int", 1),
        new("threads", "Threads (0: all cores)", "int", 0),
    ];

    public static readonly IReadOnlyList<BotKind> Kinds =
    [
        new("search", "Search", "Plays each option out many times with the heuristic bot and picks the best. The strongest bot at interactive speed.", [.. Search, .. Heuristic]),
        new("tree", "Tree search", "Information-set Monte Carlo tree search over the heuristic bot. Note: it deals your hidden cards from your actual decklist (it has no deck model yet), a mild cheat.", [new("iterations", "Iterations", "int", 48), new("horizon", "Horizon (turns)", "int", 1), new("explore", "Exploration", "real", 0.5), .. Heuristic]),
        new("heuristic", "Heuristic", "Rule-of-thumb play: curve out, attack when it's good, remove threats. Instant.", Heuristic),
        new("random", "Random", "Picks among legal actions at random.", []),
    ];

    /// <summary>The agent for <paramref name="spec"/>; <paramref name="format"/>'s playable decks are what a search guesses the opponent's deck from.</summary>
    public static IDecisionMaker Create(BotSpec spec, int seed, IReadOnlyList<Deck> formatDecks)
    {
        var own = spec.Settings ?? [];
        double Real(string key, double fallback) => own.TryGetValue(key, out var v) && double.TryParse(v, CultureInfo.InvariantCulture, out var x) ? x : fallback;
        int Whole(string key, int fallback) => own.TryGetValue(key, out var v) && int.TryParse(v, out var x) ? x : fallback;
        bool Flag(string key, bool fallback) => own.TryGetValue(key, out var v) ? v is "1" or "true" or "True" : fallback;

        HeuristicAgent Heuristic(int s) => new(s, instantChance: Real("instants", 0.25), abilityChance: Real("abilities", 0.08), extraAttackerChance: Real("extra", 0.1), mulligan: Flag("mulligan", true));
        // The bot's own decisions hold back as the search's candidates do; its rollouts stay quick.
        HeuristicAgent Restrained(int s) => new(s, instantChance: Real("instants", 0.25), abilityChance: Real("abilities", 0.08), extraAttackerChance: Real("extra", 0.1), mulligan: Flag("mulligan", true), restrain: true);
        var decks = formatDecks is { Count: > 0 } ? new DeckModel(formatDecks) : null;
        var threads = Whole("threads", 0);
        return spec.Kind switch
        {
            "random" => new RandomAgent(seed),
            "heuristic" => Restrained(seed),
            "search" => new SearchAgent(Restrained(seed), new SearchOptions(
                Rollouts: Whole("rollouts", 24), Horizon: Whole("horizon", 1), Seed: seed, RolloutPolicy: Heuristic, Decks: decks,
                Parallelism: threads > 0 ? threads : null, HoldTricks: true, HoldInstants: true)),
            "tree" => new TreeSearchAgent(Heuristic(seed), new TreeSearchOptions(
                Iterations: Whole("iterations", 48), Horizon: Whole("horizon", 1), Exploration: Real("explore", 0.5), Seed: seed, RolloutPolicy: Heuristic)),
            _ => throw new ArgumentException($"Unknown bot {spec.Kind}: {string.Join(", ", Kinds.Select(x => x.Kind))}"),
        };
    }
}
