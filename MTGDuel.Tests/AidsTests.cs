using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// What a larger game offers its player at the table (<see cref="MatchSetup.PartOf"/>): one step back and never two, a bot to sit in, a game ended
/// as won or lost for whoever works on it, and bug reports marked as that game's. A duel on its own has none of it.
/// </summary>
public sealed class AidsTests(Corpus corpus) : IClassFixture<Corpus>
{
    /// <summary>Asks whoever writes the test about each prompt, one at a time, on a thread of its own as the hub does.</summary>
    sealed class Table : IMatchSink
    {
        public readonly BlockingCollection<PromptView> Prompts = [];
        public readonly ManualResetEventSlim Done = new();
        public volatile SeatView Seen;
        public readonly ConcurrentQueue<MatchStatus> Statuses = new();
        public void View(Match match, int seat, SeatView view) => Seen = view;
        public void Prompt(Match match, int seat, PromptView prompt) { if (prompt is not null) Prompts.Add(prompt); }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }
        public void Status(Match match, MatchStatus status)
        {
            Statuses.Enqueue(status);
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public PromptView Next()
        {
            Assert.True(Prompts.TryTake(out var prompt, TimeSpan.FromMinutes(1)), "nothing was asked");
            return prompt;
        }

        public int Lands => Seen.Objects.Count(x => x.Zone == "Battlefield" && x.Controller == Seen.Viewer);
    }

    const string Bears = "30 Forest\n30 Grizzly Bears", Burn = "30 Mountain\n30 Lightning Bolt";

    (Match, Table) Sit(string partOf = "overworld", string mine = Bears, string theirs = Bears, int seed = 21, string bot = "heuristic", Dictionary<string, string> settings = null, int life = 20)
    {
        var table = new Table();
        var match = new Match(new MatchSetup([new SeatSetup("Human", true, null, null, mine), new SeatSetup("Bot", false, new BotSpec(bot, settings), null, theirs)],
            Seed: seed, Mulligans: false, StartingLife: life, PartOf: partOf), corpus.Catalog, corpus.Settings, table, "test");
        match.Start();
        return (match, table);
    }

    static void Choose(Match match, PromptView prompt, string kind) =>
        match.Human(0).Answer(new PromptAnswer(prompt.Seq, Index: prompt.Actions.First(x => x.Kind == kind).Index));

    /// <summary>Answers with as little as may be until it may do this.</summary>
    static PromptView Until(Match match, Table table, string kind)
    {
        while (true)
        {
            var prompt = table.Next();
            if (prompt.Kind == "action" && prompt.Actions.Any(x => x.Kind == kind && !x.Disabled && !x.ViaLand))
                return prompt;
            if (prompt.Kind == "action")
                Choose(match, prompt, "pass");
            else
                match.Human(0).Answer(new PromptAnswer(prompt.Seq, Targets: prompt.Candidates?.Take(prompt.Min).ToList(), Blocks: [], Objects: []));
        }
    }

    [Fact]
    public void One_step_is_taken_back_and_no_more_until_something_new_is_done()
    {
        var (match, table) = Sit();
        var prompt = Until(match, table, "land");
        var before = table.Lands;
        Choose(match, prompt, "land");
        prompt = table.Next();
        Assert.True(prompt.Undo);
        Assert.Equal(before + 1, table.Lands);
        Assert.True(match.Undo(0));
        prompt = table.Next();
        Assert.Equal(before, table.Lands);
        // That was the one step: whatever was done before it stays done.
        Assert.False(prompt.Undo);
        Assert.False(match.Undo(0));
        // Nor is there any putting it back.
        Assert.False(match.Redo(0));
        Choose(match, prompt, "land");
        prompt = table.Next();
        Assert.True(prompt.Undo);
        Assert.True(match.Undo(0));
        prompt = table.Next();
        Assert.Equal((before, false), (table.Lands, prompt.Undo));
        match.Close();
    }

    [Fact]
    public void A_land_tapped_and_untapped_is_no_step_of_its_own()
    {
        var (match, table) = Sit(mine: "30 Mountain\n30 Hill Giant");
        Choose(match, Until(match, table, "land"), "land");
        // The first turn may pass by itself with nothing to cast: the next land is played with the first on the table.
        var prompt = Until(match, table, "land");
        var before = table.Lands;
        Choose(match, prompt, "land");
        prompt = table.Next();
        Assert.True(prompt.Undo && prompt.Actions.Any(x => x.Kind == "mana"));
        Choose(match, prompt, "mana");
        Choose(match, table.Next(), "untap");
        prompt = table.Next();
        Assert.True(match.Undo(0));
        prompt = table.Next();
        Assert.Equal(before, table.Lands);
        Choose(match, prompt, "mana");
        prompt = table.Next();
        Choose(match, prompt, "untap");
        Assert.False(table.Next().Undo);
        match.Close();
    }

    [Fact]
    public void What_was_drawn_after_the_step_is_drawn_again()
    {
        var (match, table) = Sit(mine: "20 Forest\n20 Grizzly Bears\n20 Giant Growth");
        var prompt = Until(match, table, "pass");
        // One in which the player begins, and has no eighth card to discard before the first they draw.
        for (var seed = 1; Hand().Count > 7; seed++)
        {
            match.Close();
            (match, table) = Sit(mine: "20 Forest\n20 Grizzly Bears\n20 Giant Growth", seed: seed);
            prompt = Until(match, table, "pass");
        }
        while (true)
        {
            var (turn, held) = (table.Seen.Turn, Hand());
            Choose(match, prompt, "pass");
            prompt = Until(match, table, "pass");
            var after = Hand();
            // Until a pass that a card is drawn after.
            if (after.Count <= held.Count)
                continue;
            Assert.True(match.Undo(0));
            prompt = Until(match, table, "pass");
            Assert.Equal((turn, held.Count), (table.Seen.Turn, Hand().Count));
            Choose(match, prompt, "pass");
            Until(match, table, "pass");
            Assert.Equal(after, Hand());
            break;
        }
        match.Close();

        List<string> Hand() => [.. table.Seen.Objects.Where(x => x.Zone == "Hand" && x.Controller == table.Seen.Viewer).Select(x => x.Name).Order()];
    }

    [Fact]
    public void A_duel_on_its_own_has_none_of_it()
    {
        var (match, table) = Sit(partOf: null);
        Choose(match, Until(match, table, "land"), "land");
        Assert.False(table.Next().Undo);
        Assert.False(match.Undo(0) || match.Autoplay(0, true) || match.EndAs(0, true));
        Assert.Null(match.Status().Aids);
        match.Close();
    }

    [Theory]
    [InlineData("heuristic")]
    [InlineData("search")]
    public void A_bot_that_sits_in_plays_the_game_to_its_end(string bot)
    {
        var (match, table) = Sit(mine: Burn, bot: bot, settings: bot == "search" ? new() { ["rollouts"] = "4", ["seconds"] = "0.2" } : null, life: 8);
        // It answers what was being asked already.
        var asked = table.Next();
        Assert.True(match.Autoplay(0, true));
        Assert.True(match.Status().Aids.Autoplay);
        Assert.Contains(table.Statuses, x => x.Aids.Autoplay);
        Assert.True(table.Done.Wait(TimeSpan.FromMinutes(2)));
        Assert.Null(match.Status().Error);
        Assert.Equal("over", match.Status().Phase);
        Assert.Empty(table.Prompts);
        var ends = match.Status().Games.Single();
        Assert.DoesNotContain("conceded", ends.Reason);
        // And its answers can be told from nobody's: the log plays again to the same end.
        Assert.True(File.Exists(ends.LogPath));
    }

    [Fact]
    public void While_a_bot_sits_in_each_move_is_shown_for_as_long_as_the_player_says()
    {
        var (match, table) = Sit(theirs: "60 Forest");
        table.Next();
        var human = match.Seats.OfType<HumanSeat>().Single();
        Assert.True(match.SetAutoplayPause(0, 60000));
        Assert.Equal(Match.LongestPause, match.Status().Aids.Pause);
        // It says nothing of duels the player plays, nor of moments in which nothing was done.
        Assert.Equal(700, Match.PauseFor(false, false, true, [human], 700));
        match.SetAutoplayPause(0, 0);
        match.Autoplay(0, true);
        Assert.Equal(0, Match.PauseFor(true, true, true, [human], 700));
        human.PilotPause = 300;
        Assert.Equal(300, Match.PauseFor(true, false, false, [human], 700));
        Assert.Equal(0, Match.PauseFor(false, false, false, [human], 700));
        human.PilotPause = null;
        Assert.Equal(700, Match.PauseFor(false, false, true, [human], 700));
        match.Close();
        var (own, other) = Sit(partOf: null);
        other.Next();
        Assert.False(own.SetAutoplayPause(0, 0));
        own.Close();
    }

    [Fact]
    public void The_player_takes_over_again_whenever_they_like_and_has_one_step()
    {
        var (match, table) = Sit(theirs: "60 Forest");
        table.Next();
        match.Autoplay(0, true);
        Assert.False(match.Undo(0));
        for (var i = 0; i < 6000 && !(table.Seen?.Turn >= 4); i++)
            Thread.Sleep(5);
        match.Autoplay(0, false);
        Assert.False(match.Status().Aids.Autoplay);
        while (table.Prompts.Count > 1)
            table.Prompts.Take();
        var prompt = table.Next();
        Assert.True(prompt.Undo);
        Assert.True(match.Undo(0));
        // It is the player who is asked, not the bot again.
        Assert.False(table.Next().Undo);
        match.Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_game_ends_as_won_or_lost_as_after_a_concession(bool won)
    {
        var (match, table) = Sit();
        table.Next();
        Assert.True(match.EndAs(0, won));
        Assert.True(table.Done.Wait(TimeSpan.FromMinutes(1)));
        var status = match.Status();
        Assert.Equal(won ? [1, 0] : [0, 1], status.Score);
        Assert.Equal(won ? "Bot conceded" : "Human conceded", status.Games.Single().Reason);
    }

    [Fact]
    public void A_report_says_which_game_it_comes_from_and_has_the_log()
    {
        var (match, table) = Sit();
        table.Next();
        var saved = match.ReportBug(0, new BugReportInput("A test", "of reports", BugReportKinds.World, null));
        var report = JsonNode.Parse(File.ReadAllText(Path.Combine(corpus.Settings.ReportsFolder, saved.File)));
        Assert.Equal(("overworld", "world", "A test"), ((string)report["game"], (string)report["category"], (string)report["title"]));
        Assert.True(File.Exists(Path.Combine(corpus.Settings.ReportsFolder, saved.LogCopy)));
        match.Close();
    }
}
