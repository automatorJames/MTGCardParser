using MTGDuel.Server.Bots;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Conceding a game of a best-of-three gives up that game, and the next one is played.</summary>
public sealed class ConcessionTests(Corpus corpus) : IClassFixture<Corpus>
{
    sealed class Conceding : IMatchSink
    {
        public readonly ManualResetEventSlim Between = new(), Second = new(), Over = new();
        public void View(Match match, int seat, SeatView view) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }
        public void Status(Match match, MatchStatus status) => (status.Phase switch { "sideboarding" => Between, "over" => Over, _ => null })?.Set();
        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            if (match.Status().GameNumber == 2)
                Second.Set();
            else
            {
                // Pressed twice, as impatient people do.
                match.Concede(seat);
                match.Concede(seat);
            }
        }
    }

    [Fact]
    public void A_game_conceded_is_not_the_match()
    {
        var sink = new Conceding();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "20 Forest\n20 Grizzly Bears"), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "20 Mountain\n20 Boggart Brute")], BestOf: 3, Seed: 5);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Between.Wait(TimeSpan.FromMinutes(1)));
        var me = match.Status().Seats[0];
        Assert.Null(match.SubmitDeck(0, me.Main, me.Sideboard));
        Assert.True(sink.Second.Wait(TimeSpan.FromMinutes(1)), "the second game was never asked about");
        Assert.Equal([0, 1], match.Status().Score);
        match.Close();
        Assert.True(sink.Over.Wait(TimeSpan.FromMinutes(1)));
    }
}
