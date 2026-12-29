using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Logs;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGDuel.Server.Audit;

/// <summary>
/// <c>MTGDuel.Server leftout LOG... | games=50 seed=1 format=dsk [bot=search] [most=64] [threads=6] [at=113,240] [--Duel:Setting=value ...]</c>: at each choice of the bot in saved games, or in new ones between two of it, the legal plays it
/// doesn't weigh and why (<see cref="SearchAgent.LeftOut"/>). Each reason's plays are looked ahead at 16 times, its best two and the best three weighed 64 times on other deals, and a line <c>out</c> tells: the game, the choice's number, turn, step, how many
/// plans were weighed, the reason, how many plays it left out, how far the best of those was ahead of the best weighed, and both. Rollouts judge with simple players, so ahead there is a hint that a careful player would have looked at it, no more.
/// </summary>
public static class LeftOutCommand
{
    public static int Run(string[] args)
    {
        var options = args.Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && !x[0].StartsWith("--", StringComparison.Ordinal)).ToDictionary(x => x[0], x => x[1]);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var builder = WebApplication.CreateBuilder([.. args.Where(x => x.StartsWith("--", StringComparison.Ordinal))]);
        var settings = builder.Configuration.GetSection("Duel").Get<DuelSettings>() ?? new DuelSettings();
        settings.ResolveAgainst(builder.Environment.ContentRootPath);
        var logs = args.Where(x => !x.Contains('=') && File.Exists(x)).ToList();
        var games = Number("games", 0);
        if (logs.Count == 0 && games == 0 || !File.Exists(settings.RulesPath))
        {
            Console.WriteLine($"leftout: {(File.Exists(settings.RulesPath) ? "no log given, nor games=" : $"no rules at {settings.RulesPath}")}: leftout LOG... | games=50 [--Duel:RulesPath=...]");
            return 2;
        }
        var catalog = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        BotSpec Spec(string text, string more) => (text + more).Split(',') is var parts ? new(parts[0], parts.Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1])) : null;
        var (bot, threads, most) = (options.GetValueOrDefault("bot", "search"), Number("threads", 6), Number("most", 64));
        var at = options.GetValueOrDefault("at")?.Split(',').Select(int.Parse).ToHashSet();
        var writing = new object();
        void Say(string line)
        {
            lock (writing)
                Console.WriteLine(line);
        }

        void Look(SearchAgent asked, SearchAgent judge, string name, Game game, int index, ChooseAction choose)
        {
            var state = game.State;
            List<string> tooMany = [];
            var (weighed, left) = asked.LeftOut(game, choose, most, tooMany);
            foreach (var kind in tooMany)
                Say($"many\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{kind}\t{weighed.Count}");
            Say($"choice\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{weighed.Count}\t{left.Count}");
            if (left.Count == 0)
                return;
            static double Mean(double?[] x) => x.Any(y => y is not null) ? x.Average(y => y ?? 0) : -1;
            List<(Plan Plan, double Mean)> Best(List<Plan> plans, int keep)
            {
                if (plans.Count > keep)
                {
                    var first = judge.Weigh(game, choose.Player, plans, 0, 16, index).Select(Mean).ToList();
                    plans = Enumerable.Range(0, plans.Count).OrderByDescending(i => first[i]).Take(keep).Select(i => plans[i]).ToList();
                }
                return plans.Zip(judge.Weigh(game, choose.Player, plans, 16, 64, index).Select(Mean)).OrderByDescending(x => x.Second).ToList();
            }
            var known = Best(weighed, 3)[0];
            foreach (var why in left.GroupBy(x => x.Why))
                if (Best([.. why.Select(x => x.Plan)], 2)[0] is var best)
                    Say($"out\t{name}\t{index}\tT{state.Turn}\t{state.Step}\t{weighed.Count}\t{why.Key}\t{why.Count()}\t{best.Mean - known.Mean:0.000}\t{known.Mean:0.000}\t{best.Plan.Describe(state, choose.Options)}\t{known.Plan.Describe(state, choose.Options)}");
        }

        bool Asks(Game game, int index, Decision decision, PlayerId? only) => decision is ChooseAction { Paying: null } choose && (only is null || choose.Player == only) && game.CanCopy && at?.Contains(index) != false && SearchAgent.KeyStop(game.State, choose.Player)
            // (With nothing to do but pass there is still the attack, or the block, to choose.)
            && (choose.Options.Count(x => x is not (TapForMana or UndoManaTap)) > 1 || game.State.StackIsEmpty && (game.State.ActivePlayer == choose.Player ? game.State.Step == Step.BeginCombat : game.State.Step == Step.DeclareAttackers));

        Parallel.ForEach(logs, new ParallelOptions { MaxDegreeOfParallelism = threads }, log =>
        {
            var name = Path.GetFileNameWithoutExtension(log);
            try
            {
                var replay = GameReplay.Read(log);
                if (replay.Header.Players.FirstOrDefault(x => x.Kind == "bot") is not { } seat)
                    return;
                var decks = BotFactory.LikelyDecks(catalog, null, seat.Cards);
                var (asked, judge) = ((SearchAgent)BotFactory.Create(Spec(bot, ",threads=1"), 7919, decks), (SearchAgent)BotFactory.Create(Spec(bot, ",threads=1"), 104729, decks));
                replay.Run(catalog, (game, index, decision) =>
                {
                    if (Asks(game, index, decision, new PlayerId(seat.Player)))
                        Look(asked, judge, name, game, index, (ChooseAction)decision);
                });
            }
            catch (Exception ex)
            {
                Say($"stopped\t{name}\t{ex.Message.Split('\n')[0]}");
            }
            Say($"done\t{name}");
        });
        var playable = catalog.NetDecks.Where(x => x.Format == options.GetValueOrDefault("format", "dsk") && x.Playable).Select(x => new Deck(x.Archetype, catalog.Cards(x.Main))).ToList();
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = threads }, g =>
        {
            var seed = Number("seed", 1) + g;
            var rng = new Random(seed);
            var pair = playable.OrderBy(_ => rng.Next()).Take(2).ToArray();
            // (The first player's choices are looked at, in every other game the second's.)
            var watched = g % 2;
            var agents = pair.Select((_, i) => (IDecisionMaker)BotFactory.Create(Spec(bot, ",threads=1"), seed * 2 + i, playable)).ToArray();
            var (asked, judge) = ((SearchAgent)BotFactory.Create(Spec(bot, ",threads=1"), 7919 + seed, playable), (SearchAgent)BotFactory.Create(Spec(bot, ",threads=1"), 104729 + seed, playable));
            var name = $"{seed} {pair[watched].PlayerName}";
            var number = 0;
            agents[watched] = new Watched(agents[watched], (game, decision) =>
            {
                if (Asks(game, number++, decision, null))
                    Look(asked, judge, name, game, number - 1, (ChooseAction)decision);
            });
            try
            {
                Game.Start(pair, agents, seed, mulligans: true).Run(200);
            }
            catch (Exception ex)
            {
                Say($"stopped\t{name}\t{ex.Message.Split('\n')[0]}");
            }
            Say($"done\t{name}");
        });
        return 0;
    }

    sealed class Watched(IDecisionMaker inner, Action<Game, Decision> look) : IGameDecisionMaker
    {
        public DecisionResponse Decide(Game game, Decision decision)
        {
            look(game, decision);
            return inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision);
        }

        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);
    }
}
