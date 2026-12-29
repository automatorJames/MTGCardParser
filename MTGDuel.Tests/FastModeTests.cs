using System.Collections.Immutable;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Fast duel mode (only the marked steps stop, and Ctrl), passing the whole turn (numpad +), and attacking with everything from the first main phase (A).</summary>
public sealed class FastModeTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static StopPolicy Fast(params Step[] theirs) => new() { Settings = new StopSettings([nameof(Step.Main1)], theirs.Select(x => x.ToString()).ToList(), FastMode: true) };

    /// <summary>P0 with a Mountain and a Lightning Bolt, at a step of either player's turn, with an attack under way.</summary>
    Game At(Step step, PlayerId active, bool bolt = true)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        foreach (var dealt in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(dealt, Zone.Library);
        Put(game, mountain, Zone.Battlefield, P0);
        if (bolt)
            Put(game, corpus.Catalog.Definition("Lightning Bolt"), Zone.Hand, P0);
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield, active);
        game.Emit(new TurnBegan(2, active));
        game.Emit(new StepBegan(step, active));
        if (step is Step.DeclareAttackers or Step.DeclareBlockers)
            game.Emit(new AttackersDeclared(active, [bears]));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone, PlayerId player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, player);
        return id;
    }

    static ChooseAction Asked(Game game) => new(P0, game.LegalActions(P0));

    [Theory]
    [InlineData(Step.DeclareBlockers, false), InlineData(Step.DeclareAttackers, true)]
    public void Only_marked_steps_stop_even_in_combat(Step step, bool mine)
    {
        var game = At(step, mine ? P0 : P1);
        Assert.False(new StopPolicy().AutoPass(game.State, Asked(game)));
        Assert.True(Fast().AutoPass(game.State, Asked(game)));
        var marked = Fast();
        marked.Settings = marked.Settings with { MyTurn = [step.ToString()], TheirTurn = [step.ToString()] };
        Assert.False(marked.AutoPass(game.State, Asked(game)));
    }

    // The user's wish: the moment for combat tricks, the one stop fast mode makes of its own.
    [Theory]
    [InlineData(true, true, true), InlineData(false, true, false), InlineData(true, false, false)]
    public void After_the_bot_blocks_they_are_asked_when_they_have_something_to_play(bool bolt, bool blocked, bool asked)
    {
        var game = At(Step.DeclareBlockers, P0, bolt);
        if (blocked)
        {
            var blocker = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield, P1);
            game.Emit(new BlockersDeclared(P1, [(blocker, game.State.Battlefield.Single(x => x.Attacking).Id)]));
        }
        var policy = Fast();
        Assert.Equal(!asked, policy.AutoPass(game.State, Asked(game)));
        // Attacked with Ctrl held, blocked or not.
        policy.HoldCombat(game.State.Turn);
        Assert.False(policy.AutoPass(game.State, Asked(game)));
        // With the turn passed (numpad +), not even then.
        policy.SetMode(PassMode.PassTurn, game.State.Turn);
        Assert.True(policy.AutoPass(game.State, Asked(game)));
    }

    [Theory]
    [InlineData(Step.DeclareBlockers, "Declare Blockers"), InlineData(Step.Main1, "Main 1"), InlineData(Step.Upkeep, "Upkeep")]
    public void Steps_are_named_in_words(Step step, string words) => Assert.Equal(words, step.InWords());

    [Fact]
    public void A_priority_prompt_names_its_step_in_words()
    {
        var game = At(Step.DeclareBlockers, P0);
        Assert.Equal("Declare Blockers: you have priority", Prompts.ToPrompt(1, game.State, Asked(game)).Text);
    }

    [Fact]
    public void A_question_names_the_permanent_that_asks_it()
    {
        var game = At(Step.Main1, P0);
        var asking = game.State.Battlefield.First().Id;
        Assert.Equal(asking.Value, Prompts.ToPrompt(1, game.State, new YesNo(P0, "Draw a card?") { Source = asking }).Source);
        Assert.Equal(asking.Value, Prompts.ToPrompt(2, game.State, new ChooseNumber(P0, "Choose a number", 0, 3, asking)).Source);
    }

    [Fact]
    public void Ctrl_while_the_bot_plays_stops_at_the_next_priority_once_and_ends_passing_ahead()
    {
        // With nothing to do either: they asked for it.
        var game = At(Step.Upkeep, P1, bolt: false);
        var policy = Fast();
        policy.SetMode(PassMode.PassTurn, game.State.Turn);
        Assert.True(policy.AutoPass(game.State, Asked(game)));
        policy.RequestStop();
        Assert.False(policy.AutoPass(game.State, Asked(game)));
        Assert.Equal(PassMode.None, policy.Mode);
        policy.Answered(game.State, new PassPriority());
        Assert.True(policy.AutoPass(game.State, Asked(game)));
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void Their_own_spell_stops_them_only_with_ctrl_held(bool ctrl)
    {
        var game = At(Step.Main1, P0);
        Put(game, corpus.Catalog.Definition("Mountain"), Zone.Battlefield, P0);
        Put(game, corpus.Catalog.Definition("Lightning Bolt"), Zone.Hand, P0);
        var policy = Fast();
        var before = game.State;
        var cast = Asked(game).Options.OfType<CastSpell>().First();
        game.Take(cast, P0);
        Assert.NotEmpty(game.State.Stack);
        policy.Answered(before, cast, holding: ctrl);
        Assert.Equal(!ctrl, policy.AutoPass(game.State, Asked(game)));
    }

    [Fact]
    public void A_land_tapped_by_hand_at_an_unmarked_step_keeps_priority()
    {
        var game = At(Step.Upkeep, P1);
        var policy = Fast();
        game.TapsForManaByHand = [P0];
        var tap = Asked(game).Options.First(x => x is TapForMana);
        game.Take(tap, P0);
        policy.Answered(game.State, tap);
        Assert.False(policy.AutoPass(game.State, Asked(game)));
    }

    [Theory]
    [InlineData(true, true), InlineData(false, true), InlineData(false, false), InlineData(true, false)]
    public void The_opponents_spell_stops_them_whatever_the_step_when_they_can_answer_it(bool marked, bool bolt)
    {
        var game = At(Step.Main1, P1, bolt);
        Put(game, corpus.Catalog.Definition("Mountain"), Zone.Battlefield, P1);
        Put(game, corpus.Catalog.Definition("Lightning Bolt"), Zone.Hand, P1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(), P1);
        Assert.NotEmpty(game.State.Stack);
        var policy = Fast(marked ? [Step.Main1] : []);
        Assert.Equal(!bolt, policy.AutoPass(game.State, Asked(game)));
        // Asked once for each spell.
        policy.Answered(game.State, new PassPriority());
        Assert.True(policy.AutoPass(game.State, Asked(game)));
        // Passing the turn, not even then.
        var passing = Fast(Step.Main1);
        passing.SetMode(PassMode.PassTurn, game.State.Turn);
        Assert.True(passing.AutoPass(game.State, Asked(game)));
    }

    [Fact]
    public void Passing_until_my_turn_goes_through_the_opponents_and_ends_as_mine_begins()
    {
        var game = At(Step.Main1, P0);
        var policy = new StopPolicy();
        policy.SetMode(PassMode.UntilMyTurn, game.State.Turn);
        Assert.True(policy.AutoPass(game.State, Asked(game)));
        Assert.False(policy.Attack(game.State, new ChooseAttackers(P0, [], [])));
        game.Emit(new TurnBegan(3, P1));
        game.Emit(new StepBegan(Step.End, P1));
        Assert.True(policy.AutoPass(game.State, Asked(game)));
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(policy.AutoPass(game.State, Asked(game)));
        Assert.Equal(PassMode.None, policy.Mode);
    }

    /// <summary>Plays its lands and passes, noting what is pointed out as entered straight away.</summary>
    sealed class WatchingHuman : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public readonly List<string> Entered = [];
        public int BotCreatures;

        public void View(Match match, int seat, SeatView view)
        {
            foreach (var id in view.Entered ?? [])
                Entered.Add(view.Objects.Single(x => x.Id == id && x.Zone == "Battlefield" && x.Controller != view.Viewer).Name);
            BotCreatures = Math.Max(BotCreatures, view.Objects.Count(x => x.Zone == "Battlefield" && x.Controller != view.Viewer && x.Types?.Contains("Creature") == true));
            if (view.Turn >= 10)
                Done.Set();
        }

        public void Status(Match match, MatchStatus status) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            match.Human(seat).Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: (prompt.Actions.FirstOrDefault(x => x.Kind == "land") ?? prompt.Actions.First(x => x.Kind == "pass")).Index),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                _ => new PromptAnswer(prompt.Seq, Yes: true),
            });
        }
    }

    // Straight in and pointed out only in fast mode, and only while the player has nothing to answer with.
    [Theory]
    [InlineData(true, "60 Mountain", true), InlineData(true, "24 Mountain\n36 Lightning Bolt", false), InlineData(false, "60 Mountain", false)]
    public void The_bots_permanents_enter_straight_away_when_they_cant_be_answered(bool fast, string deck, bool all)
    {
        var sink = new WatchingHuman();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, deck), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "24 Forest\n36 Grizzly Bears")],
            Seed: 21, Mulligans: false);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Human(0).Stops.Settings = StopSettings.Default with { FastMode = fast };
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        match.Close();
        Assert.True(sink.BotCreatures > 0);
        if (all)
            Assert.True(sink.Entered.Count >= sink.BotCreatures);
        else
            Assert.Empty(sink.Entered);
        Assert.All(sink.Entered, x => Assert.Equal("Grizzly Bears", x));
    }

    /// <summary>Plays out its hand, attacks with Ctrl held or not, and notes where it's given priority in that combat.</summary>
    sealed class TrickyHuman(bool hold, bool fromMain) : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public readonly List<string> Asked = [];
        SeatView _view;
        int _attackTurn = -1;

        public void View(Match match, int seat, SeatView view)
        {
            _view = view;
            if (_attackTurn > 0 && view.Turn > _attackTurn)
                Done.Set();
        }

        public void Status(Match match, MatchStatus status) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null || Done.IsSet)
                return;
            var human = match.Human(seat);
            if (prompt.Kind == "action")
            {
                if (_view.Turn == _attackTurn)
                    Asked.Add(_view.Step);
                var play = _attackTurn > 0 ? null : prompt.Actions.FirstOrDefault(x => x.Kind is "land" or "cast" && !x.Disabled && !x.ViaLand);
                var attacks = play is null && _attackTurn < 0 && _view.Step == "Main1" && _view.ActivePlayer == _view.Viewer
                    && _view.Objects.Any(x => x.Zone == "Battlefield" && x.Controller == _view.Viewer && x.Types.Contains("Creature") && !x.Sick);
                if (attacks && fromMain)
                {
                    _attackTurn = _view.Turn;
                    human.Stops.SetMode(PassMode.AttackWithAll, match.CurrentTurn);
                }
                human.Answer(new PromptAnswer(prompt.Seq, Index: (play ?? prompt.Actions.First(x => x.Kind == "pass")).Index, Hold: attacks && fromMain && hold));
                return;
            }
            if (prompt.Kind == "attackers")
                _attackTurn = _view.Turn;
            human.Answer(prompt.Kind switch
            {
                "attackers" => new PromptAnswer(prompt.Seq, Objects: prompt.Attackers, Hold: hold),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                _ => new PromptAnswer(prompt.Seq, Yes: true),
            });
        }
    }

    // The user's report: Ctrl held as they committed the attack gave them no chance to play a combat trick.
    [Theory]
    [InlineData(true, false), InlineData(true, true), InlineData(false, false), InlineData(false, true)]
    public void Ctrl_held_as_they_attack_gives_priority_before_and_after_blocks(bool hold, bool fromMain)
    {
        var sink = new TrickyHuman(hold, fromMain);
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "24 Forest\n36 Grizzly Bears"), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "24 Forest\n36 Grizzly Bears")],
            Seed: 21, Mulligans: false);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Human(0).Stops.Settings = new StopSettings([nameof(Step.Main1)], [], SkipWhenNothingToDo: false, FastMode: true);
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        match.Close();
        Assert.Equal(hold ? ["DeclareAttackers", "DeclareBlockers"] : [], sink.Asked);
    }

    [Fact]
    public void Ctrl_held_as_they_pass_gives_them_the_next_priority()
    {
        var game = At(Step.Upkeep, P1);
        var policy = Fast();
        policy.Answered(game.State, new PassPriority(), holding: true);
        Assert.False(policy.AutoPass(game.State, Asked(game)));
        policy.Answered(game.State, new PassPriority());
        Assert.True(policy.AutoPass(game.State, Asked(game)));
    }

    [Fact]
    public void Doing_something_else_on_the_way_to_the_attack_drops_it()
    {
        var game = At(Step.BeginCombat, P0);
        var policy = new StopPolicy();
        policy.SetMode(PassMode.AttackWithAll, game.State.Turn);
        Assert.True(policy.AutoPass(game.State, Asked(game)));
        policy.Answered(game.State, Asked(game).Options.OfType<CastSpell>().First());
        Assert.Equal(PassMode.None, policy.Mode);
    }

    /// <summary>Plays lands and creatures, then ends each first main phase with the given pass mode; in the opponent's turn too when passing the turn.</summary>
    sealed class PassingHuman(PassMode mode, bool undoFirst = false) : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public int AttackersAsked, Attacks, Priorities, Ended;
        public bool? Undone;
        public string AskedAfterUndo;
        SeatView _view;

        public void View(Match match, int seat, SeatView view) => _view = view;
        public void Status(Match match, MatchStatus status)
        {
            if (status.Phase is "over" or "error")
                Done.Set();
        }

        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines)
        {
            Attacks += lines.Count(x => x.Kind == "combat" && x.Text.StartsWith("You attacked", StringComparison.Ordinal));
        }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            var human = match.Human(seat);
            if (Undone == true && AskedAfterUndo is null)
            {
                AskedAfterUndo = $"{prompt.Kind} {_view.Step}";
                match.Concede(seat);
                return;
            }
            if (undoFirst && Attacks > 0 && Undone is null)
            {
                Undone = match.Undo(seat);
                return;
            }
            if (prompt.Kind == "attackers")
                AttackersAsked++;
            if (prompt.Kind == "action")
            {
                var play = prompt.Actions.FirstOrDefault(x => x.Kind is "land" or "cast" && !x.Disabled && !x.ViaLand);
                if (play is null || _view.ActivePlayer != _view.Viewer)
                {
                    Priorities++;
                    if (_view.Step == "Main1" || mode == PassMode.PassTurn)
                    {
                        human.Stops.SetMode(mode, match.CurrentTurn);
                        Ended++;
                    }
                    play = prompt.Actions.First(x => x.Kind == "pass");
                }
                human.Answer(new PromptAnswer(prompt.Seq, Index: play.Index));
                return;
            }
            human.Answer(prompt.Kind switch
            {
                "mulligan" => new PromptAnswer(prompt.Seq, Yes: true),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                _ => new PromptAnswer(prompt.Seq, Number: prompt.Min),
            });
        }
    }

    Match Start(PassingHuman sink)
    {
        // The bot has nothing but lands: the human's bears attack freely, and decking or damage ends the game.
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "24 Forest\n36 Grizzly Bears"), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "60 Mountain")],
            Seed: 21, Mulligans: false, Debug: true);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        // Asked in the first main phase whether or not there's something left to do.
        match.Human(0).Stops.Settings = StopSettings.Default with { SkipWhenNothingToDo = false };
        match.Start();
        return match;
    }

    /// <summary>Plays out its hand and attacks with nothing, noting the turns it could attack in and those it was asked in.</summary>
    sealed class AskedHuman : IMatchSink
    {
        public readonly ManualResetEventSlim Done = new();
        public readonly SortedSet<int> Could = [], Asked = [];
        SeatView _view;

        public void View(Match match, int seat, SeatView view)
        {
            _view = view;
            if (view.ActivePlayer == view.Viewer && view.Step == "DeclareAttackers")
                Could.Add(view.Turn);
            if (view.Turn >= 16)
                Done.Set();
        }

        public void Status(Match match, MatchStatus status) { }
        public void Log(Match match, int seat, IReadOnlyList<LogLine> lines) { }

        public void Prompt(Match match, int seat, PromptView prompt)
        {
            if (prompt is null)
                return;
            if (prompt.Kind == "attackers")
                Asked.Add(_view.Turn);
            match.Human(seat).Answer(prompt.Kind switch
            {
                "action" => new PromptAnswer(prompt.Seq, Index: (prompt.Actions.FirstOrDefault(x => x.Kind is "land" or "cast" && !x.Disabled && !x.ViaLand) ?? prompt.Actions.First(x => x.Kind == "pass")).Index),
                "targets" or "bottom" => new PromptAnswer(prompt.Seq, Targets: prompt.Candidates.Take(prompt.Min).ToList()),
                "attackers" => new PromptAnswer(prompt.Seq, Objects: []),
                "blockers" => new PromptAnswer(prompt.Seq, Blocks: []),
                _ => new PromptAnswer(prompt.Seq, Yes: true),
            });
        }
    }

    // The user's wish: the declaration of attackers always waits for them, however little else they could do.
    [Fact]
    public void Attackers_are_asked_for_on_every_turn_they_could_attack()
    {
        var sink = new AskedHuman();
        var setup = new MatchSetup([new SeatSetup("Human", true, null, null, "24 Forest\n36 Grizzly Bears"), new SeatSetup("Bot", false, new BotSpec("heuristic"), null, "60 Mountain")],
            Seed: 21, Mulligans: false);
        var match = new Match(setup, corpus.Catalog, corpus.Settings, sink, "test");
        match.Human(0).Stops.Settings = new StopSettings([nameof(Step.Main1)], [], FastMode: true);
        match.Start();
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(1)));
        match.Close();
        Assert.True(sink.Asked.Count >= 4);
        Assert.Equal(sink.Could, sink.Asked);
    }

    // + pressed as the opponent's turn ended, reaching the server in the player's own: their attack is still theirs.
    [Fact]
    public void Passing_a_turn_that_is_already_over_doesnt_pass_the_next()
    {
        var game = At(Step.Main1, P0);
        var policy = Fast();
        policy.SetMode(PassMode.PassTurn, game.State.Turn - 1);
        Assert.Null(policy.Attack(game.State, new ChooseAttackers(P0, [], [])));
        Assert.False(policy.AutoPass(game.State, Asked(game)));
        policy.SetMode(PassMode.UntilMyTurn, game.State.Turn - 1);
        Assert.Null(policy.Attack(game.State, new ChooseAttackers(P0, [], [])));
        Assert.False(policy.AutoPass(game.State, Asked(game)));
    }

    [Fact]
    public void Passing_the_turn_never_asks_for_attackers_and_attacks_with_nothing()
    {
        var sink = new PassingHuman(PassMode.PassTurn);
        var match = Start(sink);
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(2)));
        Assert.True(sink.Ended > 5);
        Assert.Equal((0, 0), (sink.AttackersAsked, sink.Attacks));
        match.Close();
    }

    [Fact]
    public void Attacking_from_the_main_phase_declares_every_creature_without_asking()
    {
        var sink = new PassingHuman(PassMode.AttackWithAll);
        var match = Start(sink);
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(2)));
        Assert.Equal(0, sink.AttackersAsked);
        Assert.True(sink.Attacks > 1);
        match.Close();
    }

    [Fact]
    public void Undoing_an_attack_from_the_main_phase_goes_back_to_that_main_phase()
    {
        var sink = new PassingHuman(PassMode.AttackWithAll, undoFirst: true);
        var match = Start(sink);
        Assert.True(sink.Done.Wait(TimeSpan.FromMinutes(2)));
        Assert.Equal("action Main1", sink.AskedAfterUndo);
        match.Close();
    }
}
