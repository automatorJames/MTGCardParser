using System.Text.Json;
using MTGDuel.Server;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;
using Xunit;
using Xunit.Abstractions;

namespace MTGDuel.Tests;

/// <summary>What is measured by the clock runs when nothing else does.</summary>
[CollectionDefinition("By the clock", DisableParallelization = true)]
public sealed class ByTheClock;

/// <summary>The search bot plays its close choices out while the player thinks, never while they wait, and learns nothing by it that it may not know.</summary>
[Collection("By the clock")]
public sealed class IdleThinkingTests(Corpus corpus, ITestOutputHelper output) : IClassFixture<Corpus>
{
    static readonly PlayerId Person = new(0), Bot = new(1);

    // (Every choice is close, and played out quickly.)
    static readonly Dictionary<string, string> Quick = new() { ["rollouts"] = "4", ["closedeals"] = "2", ["closewithin"] = "1", ["closeturns"] = "1", ["closerolls"] = "2", ["threads"] = "2" };

    string Deck(string name) => corpus.Catalog.NetDecks.First(x => x.Playable && x.Id.Contains(name)).Id;

    static SearchAgent Agent(Dictionary<string, string> settings) => (SearchAgent)BotFactory.Create(new("search", settings), 7, null);

    static string Seen(GameState state, PlayerId player) => JsonSerializer.Serialize(ViewProjector.Project(state, player, new("", 0, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>())));

    sealed class Stopped : Exception;

    sealed class Asking(Func<Game, ChooseAction, bool> stops) : IGameDecisionMaker
    {
        readonly HeuristicAgent _plays = new(3);
        public DecisionResponse Decide(GameState state, Decision decision) => _plays.Decide(state, decision);
        public DecisionResponse Decide(Game game, Decision decision) => decision is ChooseAction { Paying: null } choose && stops(game, choose) ? throw new Stopped() : _plays.Decide(game.State, decision);
    }

    /// <summary>A game stopped where a player is asked for an action.</summary>
    (Game Game, ChooseAction Asked) StoppedAt(PlayerId player, Func<GameState, bool> where)
    {
        (Game, ChooseAction)? found = null;
        var agent = new Asking((game, choose) =>
        {
            if (choose.Player != player || !where(game.State))
                return false;
            found = (game.Copy([new PassiveAgent(), new PassiveAgent()]), choose);
            return true;
        });
        var decks = new[] { "dsk/r-w-aggro", "dsk/g-w-survival" }.Select(x => corpus.Catalog.NetDecks.First(y => y.Id.Contains(x))).Select(x => new Deck(x.Id, corpus.Catalog.Cards([.. x.Main]))).ToList();
        try
        {
            Game.Start(decks, [agent, agent], 12, startingLife: 20).Run(40);
        }
        catch (Stopped)
        {
        }
        Assert.NotNull(found);
        return found.Value;
    }

    [Fact]
    public void Positions_the_bot_cannot_tell_apart_are_one_position()
    {
        var (game, _) = StoppedAt(Person, x => x.Turn >= 7 && x.IsMainPhase && x.Player(Person).Hand.Count > 0);
        var seen = Seen(game.State, Bot);
        // The player's hand and both libraries dealt again: other cards there, the same position to the bot.
        var dealt = Enumerable.Range(1, 5).Select(x => HiddenInformation.Redeal(game.State, Bot, new Random(x))).ToList();
        Assert.Contains(dealt, x => Seen(x, Person) != Seen(game.State, Person));
        Assert.All(dealt, x => Assert.Equal(seen, Seen(x, Bot)));
        // Negative case: what it does see tells positions apart.
        Assert.NotEqual(seen, Seen(game.State with { Players = [.. game.State.Players.Select(x => x.Id == Person ? x with { Life = 3 } : x)] }, Bot));
    }

    [Fact]
    public void Close_choices_are_played_out_ahead_and_none_on_the_bots_own_time()
    {
        var (game, asked) = StoppedAt(Person, x => x.Turn >= 5 && x.ActivePlayer == Person && x.Step == Step.Main2 && x.StackIsEmpty);
        var bot = Agent(Quick);
        bot.Idle = new(Seen, 4);
        var before = Seen(game.State, Person);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var thinking = new Thread(() => bot.ThinkAhead(game, asked, () => Agent(Quick), () => Agent(new() { ["closedeals"] = "0", ["rollouts"] = "4" }), stop.Token), 64 << 20);
        thinking.Start();
        thinking.Join();
        output.WriteLine($"{bot.Idle.Positions} positions, {bot.Idle.Playouts} playouts");
        Assert.True(bot.Idle.Playouts > 0);
        Assert.Equal(before, Seen(game.State, Person));

        // The game goes on by the likeliest play, passing: the bot's choices are looked up, those not thought of made without.
        SearchAgent Plays(IdlePlayouts idle, List<int> found)
        {
            var agent = Agent(Quick);
            agent.Idle = idle;
            try
            {
                game.Copy([new PassiveAgent(), new Told(agent, () => found.Add(agent.LastPlayedOut?.Deals ?? 0))]).Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn + 1);
            }
            catch (Stopped)
            {
            }
            return agent;
        }
        var (known, unknown) = (new List<int>(), new List<int>());
        var done = bot.Idle.Playouts;
        Plays(bot.Idle, known);
        Plays(new(Seen, 4), unknown);
        Assert.Contains(known, x => x > 0);
        Assert.NotEmpty(unknown);
        Assert.All(unknown, x => Assert.Equal(0, x));
        Assert.Equal(done, bot.Idle.Playouts);
        bot.Idle.Close();
    }

    sealed class Told(SearchAgent agent, Action told) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => agent.Decide(state, decision);
        public DecisionResponse Decide(Game game, Decision decision)
        {
            var searched = agent.Stats.Searched;
            var answer = agent.Decide(game, decision);
            if (agent.Stats.Searched > searched)
                told();
            return answer;
        }
    }

    [Fact]
    public void Only_a_bot_against_a_person_waits_for_idle_time_and_a_setting_turns_it_off()
    {
        Assert.True(BotFactory.OnlyWhileIdle(new("search")));
        Assert.True(BotFactory.OnlyWhileIdle(new("search", new() { ["closeidle"] = "" })));
        Assert.False(BotFactory.OnlyWhileIdle(new("search", new() { ["closeidle"] = "0" })));
        Assert.False(BotFactory.OnlyWhileIdle(new("heuristic")));
        IdlePlayouts Idle(bool person, string setting)
        {
            var settings = new Dictionary<string, string>(Quick);
            if (setting is not null)
                settings["closeidle"] = setting;
            var match = new Match(new([new SeatSetup("One", person, person ? null : new BotSpec("heuristic"), Deck("dsk/r-w-aggro")), new SeatSetup("Search", false, new BotSpec("search", settings), Deck("dsk/g-w-survival"))], Seed: 5),
                corpus.Catalog, corpus.Settings, new Hasty(), "test");
            var seat = match.Bot(1);
            seat.NewGame();
            return seat.Idle;
        }
        Assert.NotNull(Idle(true, null));
        Assert.Null(Idle(true, "0"));
        Assert.Null(Idle(false, null));
    }

    /// <summary>Passes or plays the first thing offered, after a moment's thought; a longer one at every fifth action, for it's only while the player is asked for one that the bot thinks ahead.</summary>
    sealed class Hasty : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public MatchStatus Last;
        int _asked, _actions;
        public void View(Match match, int seat, SeatView view) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }
        public void Status(Match match, MatchStatus status)
        {
            Last = status;
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        // A long pause lasts until the bot has played something out, for the first time longer: on a busy computer four seconds may not be enough.
        static async Task Pause(Match match, bool pauses)
        {
            await Task.Delay(300);
            var (idle, since) = (match.Bot(1).Idle, System.Diagnostics.Stopwatch.StartNew());
            while (pauses && since.Elapsed < TimeSpan.FromSeconds(idle.Playouts > 0 ? 4 : 15))
                await Task.Delay(100);
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            // (Conceding ends the game while the bot is thinking ahead.)
            if (++_asked > 30)
            {
                match.Human(seat).Abandon("conceded");
                return;
            }
            Pause(match, prompt.Kind == "action" && ++_actions % 5 == 0).ContinueWith(_ => match.Human(seat).Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: (prompt.Actions.FirstOrDefault(x => x.Kind is "land" or "cast" && !x.Disabled && !x.ViaLand) ?? prompt.Actions.First(x => x.Kind == "pass")).Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: prompt.Attackers),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                _ => new PromptAnswer(prompt.Seq, Number: prompt.Min),
            }));
        }
    }

    [Fact]
    public void A_match_is_played_with_the_bot_thinking_ahead_and_its_log_replays()
    {
        var sink = new Hasty();
        var match = new Match(new([new SeatSetup("Human", true, null, Deck("dsk/r-w-aggro")), new SeatSetup("Search", false, new BotSpec("search", Quick), Deck("dsk/g-w-survival"))], Seed: 5), corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(5)), "the match didn't finish");
        var game = Assert.Single(sink.Last.Games);
        var seat = match.Bot(1);
        output.WriteLine($"{game.Reason} on turn {game.Turns}; {seat.Idle.Positions} positions, {seat.Idle.Playouts} playouts");
        Assert.DoesNotContain("engine error", game.Reason);
        Assert.Null(seat.ThinkingError);
        Assert.True(seat.Idle.Playouts > 0);
        var replayed = GameReplay.Read(game.LogPath).Run(corpus.Catalog);
        Assert.Equal(game.Turns, replayed.State.Turn);
    }
}
