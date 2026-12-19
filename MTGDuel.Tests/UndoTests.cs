using System.Collections.Concurrent;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// Ctrl+Z in a debug match: the game goes back to before the human's last action of their own, the bot's actions since
/// undone with it. The same game is started again from its seed and every answer replayed up to that one, which the
/// human is asked again; the log is sent again from its first line.
/// </summary>
public sealed class UndoTests(Corpus corpus) : IClassFixture<Corpus>
{
    const string Burn = "30 Mountain\n30 Lightning Bolt";

    /// <summary>Plays the first land it can, then at the next prompt asks to undo, and records what it's asked after.</summary>
    sealed class UndoingHuman(bool undo = true) : IMatchSink
    {
        public readonly ManualResetEventSlim Rewound = new();
        public readonly ManualResetEventSlim Done = new();
        public readonly ConcurrentQueue<string> Notes = new();
        public PromptView Before, After;
        public SeatView ViewBefore, ViewAfter;
        public bool? Accepted;
        public int FirstLineAfterUndo = -1, FirstLine = -1;
        SeatView _view;
        int _stage;

        public void View(Match match, int seat, SeatView view) => _view = view;
        public void Status(Match match, MatchStatus status)
        {
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines)
        {
            Notes.Enqueue($"stage {_stage}: lines {lines.FirstOrDefault()?.Index}..{lines.LastOrDefault()?.Index} ({lines.Count})");
            if (FirstLine < 0 && lines.Count > 0)
                FirstLine = lines[0].Index;
            if (_stage == 2 && FirstLineAfterUndo < 0 && lines.Count > 0)
                FirstLineAfterUndo = lines[0].Index;
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            if (_stage == 0 && prompt.Kind == "action" && prompt.Actions.FirstOrDefault(x => x.Kind == "land") is { } land)
            {
                (Before, ViewBefore, _stage) = (prompt, _view, 1);
                human.Answer(new PromptAnswer(prompt.Seq, Index: land.Index));
                return;
            }
            if (_stage == 1 && undo)
            {
                _stage = 2;
                Accepted = match.Undo(seat);
                Notes.Enqueue($"undo asked at {prompt.Kind}: {prompt.Text}");
                if (Accepted == true)
                    return;
            }
            if (_stage == 2 && prompt.Kind == "action")
            {
                (After, ViewAfter, _stage) = (prompt, _view, 3);
                Rewound.Set();
                match.Concede(seat);
                return;
            }
            if (_stage == 1 && !undo)
            {
                Accepted = match.Undo(seat);
                Rewound.Set();
                match.Concede(seat);
                return;
            }
            human.Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: prompt.Actions.First(x => x.Kind == "pass").Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                _ => new PromptAnswer(prompt.Seq),
            });
        }
    }

    /// <summary>
    /// Plays a land, undoes it at the next prompt, then (Ctrl+Y) redoes it at the prompt after; with <paramref name="answerFirst"/>,
    /// passes once before asking to redo, which changes history so there's nothing to redo.
    /// </summary>
    sealed class RedoingHuman(bool answerFirst = false) : IMatchSink
    {
        public readonly ManualResetEventSlim Finished = new();
        public SeatView Played, Undone, Redone;
        public bool? Redid;
        SeatView _view;
        int _stage;

        public void View(Match match, int seat, SeatView view) => _view = view;
        public void Status(Match match, MatchStatus status) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            switch (_stage)
            {
                case 0 when prompt.Kind == "action" && prompt.Actions.FirstOrDefault(x => x.Kind == "land") is { } land:
                    _stage = 1;
                    human.Answer(new PromptAnswer(prompt.Seq, Index: land.Index));
                    return;
                case 1:
                    (Played, _stage) = (_view, 2);
                    match.Undo(seat);
                    return;
                case 2 when prompt.Kind == "action":
                    (Undone, _stage) = (_view, 3);
                    if (answerFirst)
                    {
                        human.Answer(new PromptAnswer(prompt.Seq, Index: prompt.Actions.First(x => x.Kind == "land").Index));
                        return;
                    }
                    Redid = match.Redo(seat);
                    return;
                case 3:
                    if (answerFirst)
                        Redid = match.Redo(seat);
                    (Redone, _stage) = (_view, 4);
                    Finished.Set();
                    match.Concede(seat);
                    return;
            }
            human.Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: prompt.Actions.First(x => x.Kind == "pass").Index),
                _ => new PromptAnswer(prompt.Seq),
            });
        }
    }

    [Fact]
    public void Redo_puts_back_what_undo_took_back()
    {
        var sink = new RedoingHuman();
        var match = Start(sink, debug: true);
        Assert.True(sink.Finished.Wait(TimeSpan.FromMinutes(2)));
        Assert.True(sink.Redid);
        Assert.Equal(MyLands(sink.Played) - 1, MyLands(sink.Undone));
        Assert.Equal(MyLands(sink.Played), MyLands(sink.Redone));
        Assert.Equal(MyHand(sink.Played), MyHand(sink.Redone));
        match.Close();
    }

    [Fact]
    public void A_new_answer_after_undo_leaves_nothing_to_redo()
    {
        var sink = new RedoingHuman(answerFirst: true);
        var match = Start(sink, debug: true);
        Assert.True(sink.Finished.Wait(TimeSpan.FromMinutes(2)));
        Assert.False(sink.Redid);
        match.Close();
    }

    /// <summary>Passes until the bot has played a land, plays one of its own, undoes it and times the wait for the next prompt.</summary>
    sealed class TimedUndo : IMatchSink
    {
        public readonly ManualResetEventSlim Finished = new();
        public long Waited = -1;
        readonly System.Diagnostics.Stopwatch _watch = new();
        volatile bool _botLand;
        int _stage;

        public void View(Match match, int seat, SeatView view) { }
        public void Status(Match match, MatchStatus status)
        {
            if (status.Phase is "over" or "error")
                Finished.Set();
        }

        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines)
        {
            if (lines.Any(x => x.Text.StartsWith("Bot played")))
                _botLand = true;
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            if (_stage == 0 && _botLand && prompt.Kind == "action" && prompt.Actions.FirstOrDefault(x => x.Kind == "land") is { } land)
            {
                _stage = 1;
                human.Answer(new PromptAnswer(prompt.Seq, Index: land.Index));
                return;
            }
            if (_stage == 1)
            {
                _stage = 2;
                _watch.Start();
                match.Undo(seat);
                return;
            }
            if (_stage == 2)
            {
                Waited = _watch.ElapsedMilliseconds;
                _stage = 3;
                match.Concede(seat);
                Finished.Set();
                return;
            }
            human.Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: prompt.Actions.First(x => x.Kind == "pass").Index),
                "mulligan" or "yesno" => new PromptAnswer(prompt.Seq, Yes: true),
                _ => new PromptAnswer(prompt.Seq),
            });
        }
    }

    [Fact]
    public void Undo_doesnt_hold_the_screen_for_what_the_bot_did_before()
    {
        // The bot's actions in the log sent again after a rewind were seen already: no pause for them (the usual 2 s here).
        var delay = corpus.Settings.BotActionDelayMs;
        corpus.Settings.BotActionDelayMs = 2000;
        try
        {
            var sink = new TimedUndo();
            var match = Start(sink, debug: true);
            Assert.True(sink.Finished.Wait(TimeSpan.FromMinutes(2)));
            match.Close();
            Assert.InRange(sink.Waited, 0, 1500);
        }
        finally
        {
            corpus.Settings.BotActionDelayMs = delay;
        }
    }

    Match Start(IMatchSink sink, bool debug)
    {
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, Burn), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, Burn)],
            Seed: 21, Mulligans: false, Debug: debug);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        return match;
    }

    /// <summary>
    /// Plays a land, casts Lightning Bolt and backs out of its target, then asks to undo: what's asked after, and the board
    /// before the land, after backing out, and after the undo.
    /// </summary>
    sealed class BackingOutHuman : IMatchSink
    {
        public readonly ManualResetEventSlim Finished = new();
        public SeatView BeforeLand, BackedOut, Undone;
        public PromptView After;
        SeatView _view;
        int _stage;

        public void View(Match match, int seat, SeatView view) => _view = view;
        public void Status(Match match, MatchStatus status) { if (status.Phase is "over" or "error") Finished.Set(); }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            switch (_stage)
            {
                case 0 when prompt.Kind == "action" && prompt.Actions.FirstOrDefault(x => x.Kind == "land") is { } land:
                    (BeforeLand, _stage) = (_view, 1);
                    human.Answer(new PromptAnswer(prompt.Seq, Index: land.Index));
                    return;
                case 1 when prompt.Kind == "action" && prompt.Actions.FirstOrDefault(x => x.Kind == "cast") is { } bolt:
                    _stage = 2;
                    human.Answer(new PromptAnswer(prompt.Seq, Index: bolt.Index));
                    return;
                case 2 when prompt.Kind == "targets" && prompt.Cancelable:
                    _stage = 3;
                    human.Answer(new PromptAnswer(prompt.Seq, Cancel: true));
                    return;
                case 3 when prompt.Kind == "action":
                    (BackedOut, _stage) = (_view, 4);
                    match.Undo(seat);
                    return;
                case 4:
                    (Undone, After, _stage) = (_view, prompt, 5);
                    Finished.Set();
                    match.Concede(seat);
                    return;
            }
            human.Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: prompt.Actions.First(x => x.Kind == "pass").Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                _ => new PromptAnswer(prompt.Seq),
            });
        }
    }

    // Playtest report (2026-12-19): after backing out of a spell's target, Ctrl+Z only went back to choosing the target again.
    [Fact]
    public void Undo_after_backing_out_of_a_cast_takes_back_the_action_before_it()
    {
        var sink = new BackingOutHuman();
        var match = Start(sink, debug: true);
        Assert.True(sink.Finished.Wait(TimeSpan.FromMinutes(2)));
        Assert.Equal(MyLands(sink.BeforeLand) + 1, MyLands(sink.BackedOut));
        // Not the target asked again: the priority before the land was played, the land back in hand.
        Assert.Equal("action", sink.After.Kind);
        Assert.Equal(MyLands(sink.BeforeLand), MyLands(sink.Undone));
        match.Close();
    }

    static int MyLands(SeatView view) => view.Objects.Count(o => o.Zone == "Battlefield" && o.Controller == view.Viewer && o.Name == "Mountain");
    static int MyHand(SeatView view) => view.Objects.Count(o => o.Zone == "Hand" && o.Owner == view.Viewer);

    [Fact]
    public void Undo_takes_the_game_back_to_before_the_humans_last_action()
    {
        var sink = new UndoingHuman();
        var match = Start(sink, debug: true);
        Assert.True(sink.Rewound.Wait(TimeSpan.FromMinutes(2)), string.Join("; ", sink.Notes));
        Assert.True(sink.Accepted);
        // The same prompt as before the land was played, the land back in hand and not on the battlefield.
        Assert.Equal(sink.Before.Text, sink.After.Text);
        Assert.Contains(sink.After.Actions, x => x.Kind == "land");
        Assert.Equal(MyLands(sink.ViewBefore), MyLands(sink.ViewAfter));
        Assert.Equal(MyHand(sink.ViewBefore), MyHand(sink.ViewAfter));
        Assert.Equal(sink.ViewBefore.Turn, sink.ViewAfter.Turn);
        // The log is sent again from its first line.
        Assert.True(sink.FirstLineAfterUndo == sink.FirstLine, string.Join("\n", sink.Notes));
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        match.Close();
    }

    [Fact]
    public void Outside_a_debug_match_there_is_no_undo()
    {
        var sink = new UndoingHuman(undo: false);
        var match = Start(sink, debug: false);
        Assert.True(sink.Rewound.Wait(TimeSpan.FromMinutes(2)));
        Assert.False(sink.Accepted);
        match.Close();
    }

    /// <summary>
    /// Plays lands and casts creatures; when its triggers have gone on the stack in the default order (a prompt offering
    /// Reorder), asks to reorder them, and records the ordering prompt it's then asked and its answer.
    /// </summary>
    sealed class ReorderingHuman : IMatchSink
    {
        public readonly ManualResetEventSlim Finished = new();
        public PromptView Offered, Order;
        public bool? Accepted;
        public SeatView StackBefore, StackAfter;
        SeatView _view;
        int _stage;

        public void View(Match match, int seat, SeatView view) => _view = view;
        public void Status(Match match, MatchStatus status) { if (status.Phase is "over" or "error") Finished.Set(); }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            if (_stage == 0 && prompt.Reorder)
            {
                (Offered, StackBefore, _stage) = (prompt, _view, 1);
                Accepted = match.Reorder(seat);
                return;
            }
            if (_stage == 1 && prompt.Kind == "choose")
            {
                // The one the default order put to resolve last goes first now.
                (Order, _stage) = (prompt, 2);
                human.Answer(new PromptAnswer(prompt.Seq, Index: prompt.Choices.Count - 1));
                return;
            }
            if (_stage == 2 && prompt.Kind == "action")
            {
                (StackAfter, _stage) = (_view, 3);
                Finished.Set();
                match.Concede(seat);
                return;
            }
            if (_stage >= 3)
                return;
            human.Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: (prompt.Actions.FirstOrDefault(x => x.Kind == "land")
                    ?? prompt.Actions.FirstOrDefault(x => x.Kind == "cast" && !x.ViaLand) ?? prompt.Actions.First(x => x.Kind == "pass")).Index),
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                _ => new PromptAnswer(prompt.Seq),
            });
        }
    }

    // Playtest report (2026-12-18): ordering triggers was a list of names; now they go on the stack in the default order,
    // and "Change stack resolution order" goes back to order them by hand, shown as the cards.
    [Fact]
    public void Triggers_ordered_by_default_can_be_ordered_again_by_hand()
    {
        var sink = new ReorderingHuman();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "24 Mountain\n18 Akoum Hellhound\n18 Plated Geopede"),
            new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "60 Mountain")], Seed: 21, Mulligans: false);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Start();
        Assert.True(sink.Finished.Wait(TimeSpan.FromMinutes(2)));
        match.Close();

        Assert.True(sink.Accepted);
        var order = Assert.IsType<PromptView>(sink.Order);
        Assert.Equal(order.Choices.Count, order.ChoiceObjects.Count);
        Assert.False(order.Reorder);
        // The same abilities on the stack, the one chosen first now on top where the default order had it at the bottom.
        var before = sink.StackBefore.Stack.Select(x => x.Source).ToList();
        var after = sink.StackAfter.Stack.Select(x => x.Source).ToList();
        Assert.Equal(order.Choices.Count, before.Count);
        Assert.Equal(before.Order(), after.Order());
        Assert.Equal(order.ChoiceObjects[^1], after[0]);
        Assert.NotEqual(before, after);
    }
}
