using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// The bots' shorthand for the rules beside the engine's answer (<see cref="ShorthandCheck"/>), in games between simple players or, with <c>bot=search</c>, search bots:
/// <c>shorthand rules.jsonl [decks=dsk] [games=200] [seed=1] [parallel=6] [show=40] [bot=search]</c>. With <c>roles=1</c>, instead, what each instant and sorcery of the decks is taken for; with <c>roles=2</c>, of all the cards there are.
/// </summary>
public static class ShorthandCommand
{
    public static void Run(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var format = options.GetValueOrDefault("decks", "dsk");
        var decks = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).ToList();
        if (Number("roles", 0) > 0)
        {
            var all = Number("roles", 0) < 2 ? decks.SelectMany(x => x.Deck.Cards) : File.ReadLines(rulesPath).Select(x => CardDefinition.From(MTGRulesIR.Model.IrJson.Deserialize<MTGRulesIR.Model.CardRules>(x)));
            foreach (var cards in all.Where(x => x.IsInstant || x.IsSorcery).GroupBy(x => x.Name).OrderBy(x => CardRoles.Of(x.First())).ThenByDescending(x => x.Count()))
                Console.WriteLine($"{CardRoles.Of(cards.First())}\t{cards.Count()}\t{cards.Key}{(CardRoles.Of(cards.First()) is Role.Removal && CardRoles.Reach(cards.First()) is var reach and < int.MaxValue ? $" (to {reach})" : "")}");
            return;
        }
        var model = new DeckModel(decks.Select(x => x.Deck).ToList());
        var (seed, check) = (Number("seed", 1), new ShorthandCheck());
        Parallel.For(0, Number("games", 200), new ParallelOptions { MaxDegreeOfParallelism = Number("parallel", 6) }, g =>
        {
            var (first, second) = (g % decks.Count, (g + 1 + g / decks.Count) % decks.Count);
            IDecisionMaker Bot(int s) => check.Watch(options.GetValueOrDefault("bot") == "search" ? SelfPlayCommands.Service(s, model, 1, rollouts: 8) : new HeuristicAgent(s, restrain: true), $"{seed + g}");
            var game = Game.Start([decks[first].Deck, decks[second % decks.Count == first ? (first + 1) % decks.Count : second].Deck], [Bot(2 * g + seed), Bot(2 * g + seed + 1)], seed + g, mulligans: true);
            try
            {
                game.Run(40);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"game {seed + g} failed: {ex.Message.Split('\n')[0]}");
            }
        });
        foreach (var line in check.Report(Number("show", 40)))
            Console.WriteLine(line);
    }
}
