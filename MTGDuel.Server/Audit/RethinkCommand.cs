using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server rethink LOG turn=9 [seeds=10] [bot=search] [step=Main2] [study=200] [each=1] [trace=64] [onward=1 [holds=400]] [--Duel:Setting=value ...]</c>: a saved game (a report's copy of its log
/// too) played again up to a turn, and there each choice of an action the bot made put to today's bot, with as many seeds:
/// what it did then, what it does now and what its search made of the candidates. A misplay reported by a player is mended when
/// this no longer shows it. With <c>study</c>, how often each plan wins, played to the end that many times by the quick agents on both sides; with <c>each</c>, every seed's choice and its best four candidates; with <c>trace</c>, what the rollouts' player goes on to do with each candidate;
/// with <c>onward</c>, the rest of the turn as the bot plays it from there, and with
/// <c>holds</c>, mana it keeps for an instant and the permanent it would have cast played to the end that many times each.
/// With <c>against=search,people=1</c>, two bots at every choice of the whole game: where they part, a line with both plays and how often each won, played to the end
/// <c>played</c> times (200) first by the players <c>bot</c> looks ahead with, then by the other's; with <c>step=BeginCombat</c> only at its choices in that step of its own turns.
/// With <c>strong=40</c> also by the search bot on both sides, the other bot's play first (as in <c>unweighed</c>, with <c>strongbot</c> and <c>strongturns</c>); <c>at=113,240</c>: only at the choices of those numbers.
/// With <c>plays=pass/cast Shock at Hill Giant</c>, at the choices of <c>at=</c>, these two plays, whatever a bot would do.
/// With <c>all=1</c>, the whole game told as text, with what today's bot would do at each of its searched choices.
/// <c>Duel:DecksFolder</c> is the repository's <c>decks</c>, which the bot guesses the opponent's deck from, not the player's own decks.
/// Exits with 1 and says why when there was no choice to show, with 2 when it couldn't start.
/// </summary>
public static class RethinkCommand
{
    public static int Run(string[] args)
    {
        var options = args.Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && !x[0].StartsWith("--", StringComparison.Ordinal)).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var builder = WebApplication.CreateBuilder([.. args.Where(x => x.StartsWith("--", StringComparison.Ordinal))]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        int Failed(int code, string why)
        {
            Console.WriteLine($"rethink: {why}");
            return code;
        }
        if (args.FirstOrDefault(x => !x.Contains('=')) is not { } log)
            return Failed(2, "no log given: rethink LOG turn=9 [seeds=10] [step=Main2] ...");
        var places = new[] { log, Path.Combine(settings.ReportsFolder, log), Path.Combine(settings.LogsFolder, log) };
        if (places.FirstOrDefault(File.Exists) is not { } file)
            return Failed(2, $"no such log: {string.Join(", ", places)}");
        if (!File.Exists(settings.RulesPath))
            return Failed(2, $"no rules at {settings.RulesPath} (--Duel:RulesPath=...)");
        var replay = GameReplay.Read(file);
        var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        if (replay.Header.Players.FirstOrDefault(x => x.Kind == "bot") is not { } bot)
            return Failed(2, "no bot played in this game");
        var decks = Bots.BotFactory.LikelyDecks(catalog, null, bot.Cards);
        Console.WriteLine($"{bot.Name} ({bot.Bot}) with {bot.DeckId}, guessing among {decks.Count} decks");
        if (decks.Count == 0)
            Console.WriteLine($"rethink: no format under {settings.DecksFolder} holds the bot's deck, so it guesses the opponent's from nothing and may choose otherwise than in the game: --Duel:DecksFolder is the repository's decks folder.");
        // (What the bot was asked, by turn and step, and how much of what was asked for was shown.)
        var met = new List<(int Turn, Step Step)>();
        var (shown, unsearched) = (0, 0);
        string stopped = null;
        var (turn, seeds, step) = (Number("turn", 0), Number("seeds", 10), options.GetValueOrDefault("step"));
        // (As the arena writes them: search,people=1.)
        BotSpec Spec(string text)
        {
            var parts = text.Split(',');
            return new(parts[0], parts.Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]));
        }
        var spec = Spec(args.FirstOrDefault(x => x.StartsWith("bot=", StringComparison.Ordinal))?[4..] ?? "search");
        IDecisionMaker Bot(int seed) => Bots.BotFactory.Create(spec, seed, decks);
        IDecisionMaker Holding(IDecisionMaker bot)
        {
            if (bot is SearchAgent search && Number("holds", 0) is > 0 and var playouts)
                (search.HoldPlayouts, search.HeldFor) = (playouts, (_, studied, _) => Console.WriteLine($"  played to the end {playouts} times each: {string.Join(", ", studied.Plans.Zip(studied.Playouts, (plan, played) => $"{plan} won {played.Count(x => x.Won == true)}"))}"));
            return bot;
        }
        void Trace(Game game, ChooseAction choose)
        {
            if (Number("trace", 0) is not (> 0 and var rollouts) || Bot(7919) is not SearchAgent tracing)
                return;
            foreach (var plan in tracing.Plans(game, choose))
            {
                Console.WriteLine($"    after {plan.Describe(game.State, choose.Options)}:");
                foreach (var (did, count) in tracing.Trace(game, choose, plan, rollouts).Take(24))
                    Console.WriteLine($"      {count}/{rollouts}  {did}");
            }
        }
        // What the rollouts take the player for: their own choice beside the rollouts' player's. Where they part, the search looks ahead at a game nobody plays.
        void Guessed(Game game, Decision decision, DecisionResponse did)
        {
            string Told(DecisionResponse x) => decision switch
            {
                ChooseAction choose => x.Index >= 0 && x.Index < choose.Options.Count ? new Plan(x.Index).Describe(game.State, choose.Options) : "?",
                ChooseAttackers => string.Join(", ", (x.Attacks?.Select(a => a.Attacker) ?? x.Objects ?? []).OrderBy(a => a.Value)),
                _ => string.Join(", ", (x.Blocks ?? []).Select(b => $"{b.Attacker} with {b.Blocker}").Order()),
            };
            var guesses = Enumerable.Range(1, 8).Select(seed => Told(new MTGEngine.Agents.Heuristics.HeuristicAgent(seed * 7919).Decide(game.State, decision))).GroupBy(x => x).OrderByDescending(x => x.Count()).ToList();
            var share = guesses.FirstOrDefault(x => x.Key == Told(did))?.Count() ?? 0;
            Console.WriteLine($"  {(share >= 4 ? "as the rollouts" : "NOT AS THE ROLLOUTS")} ({share}/8): {string.Join("; ", guesses.Select(x => $"{(x.Key.Length == 0 ? "none" : x.Key)} {x.Count()}"))}");
        }

        // Two bots at every choice of the game: where they part, both plays to the end on the same deals, by the players each looks ahead with.
        // (plays=ONE|OTHER: two plays named, whatever the bots would do; a / between them does where neither names a Room.)
        var named = (options.GetValueOrDefault("plays") is { } both ? both.Split(both.Contains('|') ? '|' : '/').Select(x => x.Trim()).ToList() : null);
        if (named is not null and not { Count: 2 })
            return Failed(2, "plays=pass/cast Shock at Hill Giant: two plays, in the words the bot's plans have");
        if ((args.FirstOrDefault(x => x.StartsWith("against=", StringComparison.Ordinal)) ?? (named is null ? null : "against=search")) is { } rival)
        {
            var other = Spec(rival[8..]);
            var (choices, playouts, strong) = (0, Number("played", 200), Number("strong", 0));
            var strongBot = Spec(options.GetValueOrDefault("strongbot", "search,rollouts=8") + ",threads=1");
            var at = options.GetValueOrDefault("at")?.Split(',').Select(int.Parse).ToHashSet();
            try
            {
                replay.Run(catalog, (game, index, decision) =>
                {
                    if (at?.Contains(index) == false || decision is not ChooseAction { Paying: null } choose || decision.Player.Value != bot.Player || !game.CanCopy || step is not null && !(game.State.Step.ToString() == step && game.State.ActivePlayer == decision.Player))
                        return;
                    (string Taken, SearchAgent Agent) Most(BotSpec of)
                    {
                        var asked = Enumerable.Range(1, seeds).Select(seed =>
                        {
                            var agent = (SearchAgent)Bots.BotFactory.Create(of, seed * 7919, decks);
                            agent.Decide(game, decision);
                            return (Taken: agent.LastSearch is { Count: > 0 } ? agent.LastTaken : null, Agent: agent);
                        }).ToList();
                        return asked.GroupBy(x => x.Taken).OrderByDescending(x => x.Count()).First().First();
                    }
                    (string Taken, SearchAgent Agent) Named(string play, BotSpec of) => (play, (SearchAgent)Bots.BotFactory.Create(of, 7919, decks));
                    var (mine, theirs) = named is null ? (Most(spec), Most(other)) : (Named(named[0], spec), Named(named[1], other));
                    if (mine.Taken is null || theirs.Taken is null)
                        return;
                    choices++;
                    if (mine.Taken == theirs.Taken)
                        return;
                    var plans = mine.Agent.Plans(game, choose).Concat(theirs.Agent.Plans(game, choose)).GroupBy(x => x.Describe(game.State, choose.Options)).ToDictionary(x => x.Key, x => x.First());
                    if (!plans.TryGetValue(mine.Taken, out var one) || !plans.TryGetValue(theirs.Taken, out var two))
                    {
                        Console.WriteLine($"parted\t{Path.GetFileName(file)}\t{index}\tT{game.State.Turn}\t{game.State.Step}\t{mine.Taken}\t{theirs.Taken}\tnot played");
                        return;
                    }
                    var won = new[] { mine.Agent, theirs.Agent }.SelectMany(agent => agent.Study(game, choose.Player, choose.Options, [one, two], playouts, index)).Select(x => x.Count(y => y.Won == true)).ToArray();
                    Console.WriteLine($"parted\t{Path.GetFileName(file)}\t{index}\tT{game.State.Turn}\t{game.State.Step}\t{mine.Taken}\t{theirs.Taken}\t{won[0]}\t{won[1]}\t{won[2]}\t{won[3]}\t{playouts}");
                    if (strong > 0)
                        Console.WriteLine($"strong\t{Path.GetFileName(file)}\t{index}\tT{game.State.Turn}\t{game.State.Step}\tparted\t{UnweighedCommand.Strongly(mine.Agent, game, choose, [two, one], strong, index, Number("strongturns", 15), s => Bots.BotFactory.Create(strongBot, s, decks))}");
                });
            }
            catch (Exception ex) when (ex is GameReplay.Diverged or InvalidDataException)
            {
                stopped = $"the replay stopped: {ex.Message}";
            }
            Console.WriteLine($"{Path.GetFileName(file)}: {choices} choices searched by both{(stopped is null ? "" : $"; {stopped}")}");
            return 0;
        }

        // The whole game as text: what each player did, and at each choice of the bot's that is searched, what today's bot would do.
        if (Number("all", 0) > 0)
        {
            var told = new GameText(Console.Out);
            Console.WriteLine($"{Path.GetFileName(file)}: {string.Join(" against ", replay.Header.Players.Select(p => $"P{p.Player} {p.Name} with {p.DeckId}"))}; end {replay.End?["reason"]}, winner P{replay.End?["winner"]}");
            try
            {
                var last = replay.Run(catalog, (game, index, decision) =>
                {
                    var response = replay.Answers[index].Response.ToResponse();
                    if (decision is not ChooseAction { Paying: null } choose || decision.Player.Value != bot.Player)
                    {
                        if (told.Decision(game, decision, response, null) is not null && decision.Player.Value != bot.Player && decision is ChooseAction { Paying: null } or ChooseAttackers { Candidates.Count: > 0 } or ChooseBlockers { LegalBlocks.Count: > 0 })
                            Guessed(game, decision, response);
                        return;
                    }
                    var asked = Enumerable.Range(1, seeds).Select(seed =>
                    {
                        var agent = Bot(seed * 7919);
                        var now = agent is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : agent.Decide(game.State, decision);
                        var search = agent as SearchAgent;
                        var named = new Plan(now.Index).Describe(game.State, choose.Options);
                        return (now.Index, Choice: search?.LastTaken is { } taken && taken.StartsWith(named, StringComparison.Ordinal) ? taken : named, Search: search?.LastSearch ?? []);
                    }).ToList();
                    var plans = asked.SelectMany(x => x.Search).GroupBy(x => x.Plan).Select(x => (x.Key, x.Sum(y => y.Rollouts), x.Average(y => y.WinChance))).OrderByDescending(x => x.Item3).ToList();
                    var changed = asked.Count(x => x.Index != response.Index) * 2 > asked.Count;
                    told.Decision(game, decision, response, plans.Count > 0 ? plans : null);
                    if (plans.Count > 0 || changed)
                        Console.WriteLine($"  {(changed ? "TODAY OTHERWISE" : "today")}: {string.Join("; ", asked.GroupBy(x => x.Choice).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}"))}");
                });
                told.Events(last);
                return 0;
            }
            catch (Exception ex) when (ex is GameReplay.Diverged or InvalidDataException)
            {
                return Failed(1, $"the replay stopped: {ex.Message}");
            }
        }
        // A choice asked for while something resolves (at=443, with the turn): what the bot answers, and with within=1 what its rollouts make of each answer.
        var onTheWay = options.GetValueOrDefault("at")?.Split(',').Select(int.Parse).ToHashSet();
        void OnTheWay(Game game, int index, Decision decision)
        {
            var asked = Enumerable.Range(1, seeds).Select(seed =>
            {
                var agent = Bot(seed * 7919);
                var response = agent is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : agent.Decide(game.State, decision);
                return (Told: ComparedChoices.Told(game, decision, null, response), (agent as SearchAgent)?.LastWithin, (agent as SearchAgent)?.Stats);
            }).ToList();
            shown++;
            Console.WriteLine();
            Console.WriteLine($"decision {index}, turn {game.State.Turn} {game.State.Step}, {decision.Prompt?.Split('\n')[0]}: then {ComparedChoices.Told(game, decision, null, replay.Answers[index].Response.ToResponse())}; now {string.Join(", ", asked.GroupBy(x => x.Told).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}"))}");
            foreach (var answer in asked.SelectMany(x => x.LastWithin?.Answers ?? []).GroupBy(x => x.Answer).OrderByDescending(x => x.Average(y => y.WinChance)))
                Console.WriteLine($"    {answer.Average(x => x.WinChance):P1}  {answer.Average(x => x.Rollouts),5:F1} rollouts  taken {asked.Count(x => x.LastWithin?.Taken == answer.Key),2}  {answer.Key}");
            if (asked[0].Stats is { } stats)
            {
                // (strong=80: each answer weighed, played on that many times by the search bot on both sides, against the first of them.)
                if (Number("strong", 0) is > 0 and var deals && game.Way is { } way && asked.SelectMany(x => x.LastWithin?.Answers ?? []).GroupBy(x => x.Answer).OrderByDescending(x => x.Average(y => y.WinChance)).ToList() is { Count: > 1 } weighed)
                    foreach (var judged in (options.GetValueOrDefault("strongbot") ?? "search,rollouts=8").Split(';'))
                    {
                        var judge = Spec(judged + ",threads=1");
                        var (ends, why) = ComparedChoices.PlayedOn((SearchAgent)Bot(7919), s => (SearchAgent)Bot(s), way.From, [.. way.Answers.Select(x => x.Answer)], decision, [.. weighed.Select(x => x.First().Response)], deals, index, Number("strongturns", 15), s => Bots.BotFactory.Create(judge, s, decks));
                        Console.WriteLine($"    strong play ({judged}, {deals} deals): {(ends is null ? why : string.Join("; ", weighed.Select((x, i) =>
                        {
                            var apart = ends[i].Zip(ends[0], (y, z) => 100 * (y.Worth - z.Worth)).ToList();
                            var mean = apart.Average();
                            return $"{x.Key} {100 * ends[i].Average(y => y.Worth):F1}{(i == 0 ? "" : $" ({mean:+0.0;-0.0} ±{1.96 * Math.Sqrt(apart.Sum(y => (y - mean) * (y - mean)) / Math.Max(1, deals - 1) / deals):F1})")}";
                        })))}");
                    }
                Console.WriteLine($"    thrown away {asked.Sum(x => x.Stats.WithinThrown)} of {asked.Sum(x => x.Stats.WithinRollouts)}, given up {asked.Sum(x => x.Stats.WithinGivenUp)}, {asked.Average(x => x.Stats.WithinSeconds):F2} s");
            }
        }
        try
        {
            replay.Run(catalog, (game, index, decision) =>
            {
                game.Remember();
                if (onTheWay?.Contains(index) == true && decision is not ChooseAction)
                {
                    OnTheWay(game, index, decision);
                    return;
                }
                if (decision is ChooseAction { Paying: null } && decision.Player.Value == bot.Player)
                    met.Add((game.State.Turn, game.State.Step));
                if (game.State.Turn > turn)
                    throw new OperationCanceledException();
                if (game.State.Turn != turn || decision is not ChooseAction { Paying: null } choose || decision.Player.Value != bot.Player || step is not null && !game.State.Step.ToString().Equals(step, StringComparison.OrdinalIgnoreCase))
                    return;
                string Named(int i) => i >= 0 && i < choose.Options.Count ? new Plan(i).Describe(game.State, choose.Options) : "?";
                var asked = Enumerable.Range(1, seeds).Select(seed =>
                {
                    var agent = Bot(seed * 7919);
                    var search = agent as SearchAgent;
                    if (seed == 1 && search is not null)
                        search.StudyPlayouts = Number("study", 0);
                    var response = agent is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : agent.Decide(game.State, decision);
                    return (Choice: search?.LastTaken is { } taken && taken.StartsWith(Named(response.Index), StringComparison.Ordinal) ? taken : Named(response.Index), Search: search?.LastSearch ?? [], search?.Studied, PlayedOut: search?.LastPlayedOut);
                }).ToList();
                if (asked.All(x => x.Search.Count == 0) && asked.All(x => x.Choice == Named(replay.Answers[index].Response.Index)))
                {
                    unsearched++;
                    return;
                }
                shown++;
                Console.WriteLine();
                Console.WriteLine($"decision {index}, turn {turn} {game.State.Step}: then {Named(replay.Answers[index].Response.Index)}; now {string.Join(", ", asked.GroupBy(x => x.Choice).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}"))}");
                foreach (var plan in asked.SelectMany(x => x.Search).GroupBy(x => x.Plan).OrderByDescending(x => x.Average(y => y.WinChance)))
                    Console.WriteLine($"    {plan.Average(x => x.WinChance):P1}  {plan.Average(x => x.Rollouts),5:F1} rollouts  best {asked.Count(x => x.Search.Count > 0 && x.Search[0].Plan == plan.Key),2}  {plan.Key}");
                // Close choices played out by good players: each plan's word, and what it took (deals that reached the end of it, and those cut short).
                if (asked.Select(x => x.PlayedOut).Where(x => x is not null).Select(x => x.Value).ToList() is { Count: > 0 } outs)
                    Console.WriteLine($"    played out {outs.Count} of {seeds} times, {outs.Average(x => x.Seconds):F1} s, {outs.Average(x => x.Deals):F1} deals ({outs.Average(x => x.Early):F1} cut short), changed {outs.Count(x => x.Changed)}: "
                        + string.Join("; ", outs.SelectMany(x => x.Plans).GroupBy(x => x.Plan.Describe(game.State, choose.Options)).Select(g => (g.Key, Word: g.Average(x => x.Strong))).OrderByDescending(x => x.Word).Select(x => $"{x.Word:P1} {x.Key}")));
                if (Number("each", 0) > 0)
                    foreach (var one in asked)
                        Console.WriteLine($"    {one.Choice} <= {string.Join(" | ", one.Search.Take(4).Select(x => $"{x.Plan} {x.WinChance:P1}/{x.Rollouts}"))}");
                foreach (var (plan, share, count) in (asked[0].Studied is { } studied ? studied.Plans.Zip(studied.Playouts, (plan, played) => (plan, Share: played.Average(x => x.Won is { } won ? won ? 1 : 0 : 0.5), played.Count)) : []).OrderByDescending(x => x.Share))
                    Console.WriteLine($"    played to the end: {share:P1} ±{1.96 * Math.Sqrt(share * (1 - share) / count):P1}  {plan}");
                Trace(game, choose);
                // onward=N, with N above 1: that many bots play the turn on against the simple bot, and what's told is how each came out of it.
                if (Number("onward", 0) is > 1 and var many)
                {
                    var ends = Enumerable.Range(1, many).Select(seed =>
                    {
                        var did = new List<string>();
                        var on = game.Copy(game.State.Players.Select(p => p.Id == choose.Player ? new Onward(Bot(seed * 7919), null, did) : (IDecisionMaker)new MTGEngine.Agents.Heuristics.HeuristicAgent(seed)).ToList(), seed: seed);
                        on.Continue(maxTurns: int.MaxValue, throughTurn: turn);
                        var lives = on.State.Players.Select(p => p.Life).ToList();
                        return (Won: on.State.Players.Any(p => p.Id != choose.Player && p.Life <= 0) && on.State.Player(choose.Player).Life > 0, Did: string.Join(" > ", did), Life: string.Join("/", lives));
                    }).ToList();
                    Console.WriteLine($"  won this turn: {ends.Count(x => x.Won)} of {many}");
                    foreach (var end in ends.GroupBy(x => x).OrderByDescending(x => x.Count()))
                        Console.WriteLine($"    {end.Count(),2}  {(end.Key.Won ? "won" : "   ")}  life {end.Key.Life}  {end.Key.Did}");
                }
                else if (Number("onward", 0) > 0)
                    try
                    {
                        // (The other player does nothing: only what the bot goes on to do with its own turn is looked at.)
                        var onward = game.Copy(game.State.Players.Select(p => p.Id == choose.Player ? new Onward(Holding(Bot(7919)), Trace) : (IDecisionMaker)new PassiveAgent()).ToList(), seed: 1);
                        onward.Continue(maxTurns: int.MaxValue, throughTurn: turn);
                    }
                    catch (OperationCanceledException)
                    {
                    }
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is GameReplay.Diverged or InvalidDataException)
        {
            stopped = $"the replay stopped{(met.Count == 0 ? "" : $" after turn {met[^1].Turn} {met[^1].Step}")}: {ex.Message}";
        }
        if (shown > 0)
            return stopped is null ? 0 : Failed(1, stopped);
        var there = met.Where(x => x.Turn == turn).Select(x => x.Step).Distinct().ToList();
        return Failed(1, stopped is not null ? stopped
            : unsearched > 0 ? $"{unsearched} choices at turn {turn}{(step is null ? "" : $" {step}")}, none of them searched, and the bot does what it did then"
            : there.Count > 0 ? $"the bot chose nothing at turn {turn} {step}; that turn it chose at {string.Join(", ", there)}"
            : $"the bot chose no action on turn {turn}; it did on {string.Join(", ", met.Select(x => x.Turn).Distinct())}{(met.Count > 0 && met[^1].Turn > turn ? " (the game was read no further)" : "")}");
    }

    /// <summary>Plays a bot's turn on from a decision and prints each action it searches for.</summary>
    sealed class Onward(IDecisionMaker bot, Action<Game, ChooseAction> trace, List<string> did = null) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var before = (bot as SearchAgent)?.LastSearch;
            var response = bot is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : bot.Decide(game.State, decision);
            if (did is not null)
            {
                if (decision is ChooseAction { Paying: null } chosen && response.Index >= 0 && response.Index < chosen.Options.Count && chosen.Options[response.Index] is not PassPriority)
                    did.Add($"{game.State.Step}: {new Plan(response.Index).Describe(game.State, chosen.Options)}");
                else if (decision is ChooseAttackers && (response.Attacks?.Count ?? response.Objects?.Count ?? 0) is > 0 and var sent)
                    did.Add($"attack with {sent}");
            }
            else if (decision is ChooseAction { Paying: null } choose && bot is SearchAgent { LastSearch: { Count: > 0 } search } searching && !ReferenceEquals(before, search))
            {
                Console.WriteLine($"  onward, {game.State.Step}: {searching.LastTaken}");
                foreach (var plan in search)
                    Console.WriteLine($"    {plan.WinChance:P1}  {plan.Rollouts,5} rollouts  {plan.Plan}");
                trace(game, choose);
            }
            return response;
        }
    }
}
