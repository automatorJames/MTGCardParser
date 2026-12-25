using MTGDuel.Server.Bots;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Blocks the rules don't allow, declared in the browser: asked for again with the reason (the user's report: OK took one blocker for a creature with menace, and the block was dropped).</summary>
public sealed class BlockRefusalTests(Corpus corpus) : IClassFixture<Corpus>
{
    /// <summary>Casts what it can, then blocks the first creature that attacks with one creature, and with two when it is told that won't do.</summary>
    sealed class LoneBlocker : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public PromptView Asked, Again;
        public IReadOnlyList<int> Blocking;
        public int Extra;

        public void Status(Match match, MatchStatus status)
        {
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void View(Match match, int seat, SeatView view)
        {
            if (Again is not null && Blocking is null && view.Objects.Where(x => x.Blocking is { Count: > 0 }).Select(x => x.Id).ToList() is { Count: > 0 } blocking)
                Blocking = blocking;
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            if (Blocking is not null)
            {
                match.Concede(seat);
                return;
            }
            if (prompt.Kind == "blockers" && Again is null)
            {
                var attacker = prompt.Blocks[0].Attacker;
                if (Asked is null)
                {
                    Asked = prompt;
                    human.Answer(new PromptAnswer(prompt.Seq, Blocks: [prompt.Blocks[0]]));
                    return;
                }
                Again = prompt;
                human.Answer(new PromptAnswer(prompt.Seq, Blocks: prompt.Blocks.Where(x => x.Attacker == attacker).Take(2).ToList()));
                return;
            }
            if (prompt.Warning is not null)
                Extra++;
            human.Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: (prompt.Actions.FirstOrDefault(x => x.Kind == "cast") ?? prompt.Actions.First(x => x.Kind == "pass")).Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                _ => new PromptAnswer(prompt.Seq),
            });
        }
    }

    [Fact]
    public void A_lone_block_of_a_creature_with_menace_is_asked_for_again()
    {
        var sink = new LoneBlocker();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "20 Forest\n20 Ornithopter"), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "20 Mountain\n20 Boggart Brute")],
            Seed: 21, Mulligans: false, Debug: true);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromSeconds(60)));

        Assert.Null(sink.Asked.Warning);
        Assert.NotEqual(sink.Asked.Seq, sink.Again.Seq);
        Assert.Equal("Boggart Brute can't be blocked by fewer than 2 creatures.", sink.Again.Warning);
        Assert.Contains("Not allowed: Boggart Brute", sink.Again.Text);
        // What was declared comes back, to be changed, and everything that may block is offered again.
        Assert.Equal([sink.Asked.Blocks[0]], sink.Again.Declared);
        Assert.Equal(sink.Asked.Blocks, sink.Again.Blocks);
        // Two of them may.
        Assert.Equal(2, sink.Blocking.Count);
        Assert.Equal(0, sink.Extra);
    }
}
