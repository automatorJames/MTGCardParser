using MTGDuel.Server.Bots;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Between the games of a match its player is told which of the opponent's cards they have seen, and no others.</summary>
public sealed class SeenTests(Corpus corpus) : IClassFixture<Corpus>
{
    /// <summary>Passes until the opponent has something on the battlefield, and concedes that game.</summary>
    sealed class Watching : IMatchSink
    {
        public readonly ManualResetEventSlim Between = new(), Over = new();
        public void View(Match match, int seat, SeatView view) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }
        public void Status(Match match, MatchStatus status) => (status.Phase switch { "sideboarding" => Between, "over" or "error" => Over, _ => null })?.Set();
        public void Prompt(Match match, int seat, PromptView p)
        {
            if (p is null)
                return;
            if (match.PlayerView(seat) is { } view && view.Objects.Any(x => x.Zone == "Battlefield" && x.Types?.Contains("Creature") == true))
            {
                match.Concede(seat);
                return;
            }
            match.Human(seat).Answer(p.Kind switch
            {
                "action" => new PromptAnswer(p.Seq, Index: p.Actions.First(x => x.Kind == "pass").Index),
                "mulligan" => new PromptAnswer(p.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(p.Seq, Targets: p.Candidates.Take(p.Min).ToList()),
                _ => new PromptAnswer(p.Seq),
            });
        }
    }

    [Fact]
    public void What_the_opponent_showed_is_told_before_the_next_game()
    {
        var sink = new Watching();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "40 Forest"),
            new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "20 Mountain\n20 Raging Goblin\nSideboard\n4 Shatter")], BestOf: 3, Seed: 3);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        Assert.Null(match.Status().Seats[1].Seen);
        match.Start();
        Assert.True(sink.Between.Wait(TimeSpan.FromMinutes(1)));
        var seats = match.Status().Seats;
        // The land it was cast with isn't told, nor what lies in the sideboard; and the bot is told nothing.
        Assert.Equal(["Raging Goblin"], seats[1].Seen);
        Assert.Empty(seats[0].Seen);
        match.Close();
        Assert.True(sink.Over.Wait(TimeSpan.FromMinutes(1)));
    }
}
