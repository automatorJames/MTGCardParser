using System.Collections.Immutable;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Playtest;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// The playtest protocol's server side (tools/playtest/PROTOCOL.md): the delta a playtester reads between decisions,
/// the decisions answered for it, the invariant checks that need no AI, and the checks a report passes before it's saved.
/// </summary>
public sealed class PlaytestProtocolTests
{
    static PlayerView Player(int id, string name, int life, int[] hand = null, int[] graveyard = null, int library = 40) =>
        new(id, id, name, life, 0, 0, library, hand ?? [], graveyard ?? [], [], [], new ManaView(0, 0, 0, 0, 0, 0), 0, false, null);

    static ObjectView Creature(int id, string name, int controller, int power, int toughness, bool tapped = false, int damage = 0, string zone = "Battlefield") =>
        new(id, zone, controller, controller, false, name, name, Types: ["Creature"], Power: power, Toughness: toughness, Tapped: tapped, Damage: damage);

    static SeatView View(int turn, string step, PlayerView[] players, params ObjectView[] objects) =>
        new("m", 1, 0, turn, 0, step, 0, players, objects, [], false, null, false);

    [Fact]
    public void A_delta_tells_only_what_changed_one_permanent_per_line()
    {
        var before = View(3, "Main1", [Player(0, "Me", 20, hand: [10, 11]), Player(1, "Bot", 20)],
            Creature(1, "Grizzly Bears", 0, 2, 2), Creature(2, "Hill Giant", 0, 3, 3), Creature(3, "Llanowar Elves", 1, 1, 1),
            new ObjectView(10, "Hand", 0, 0, false, "Shock", "Shock"), new ObjectView(11, "Hand", 0, 0, false, "Forest", "Forest"));
        var now = View(3, "Main2", [Player(0, "Me", 18, hand: [11, 12], graveyard: [1]), Player(1, "Bot", 20)],
            Creature(1, "Grizzly Bears", 0, 2, 2, zone: "Graveyard"), Creature(2, "Hill Giant", 0, 3, 3, tapped: true, damage: 2), Creature(3, "Llanowar Elves", 1, 1, 1),
            Creature(4, "Goblin Guide", 1, 2, 2), new ObjectView(11, "Hand", 0, 0, false, "Forest", "Forest"), new ObjectView(12, "Hand", 0, 0, false, "Island", "Island"));
        var lines = new List<LogLine> { new(40, 3, "cast", "Bot casts Goblin Guide.", Step: "Main1"), new(41, 3, "damage", "Shock deals 2 damage to you.", Step: "Main1") };

        var text = CompactText.Delta(before, now, lines, ["pass", "pass"]);

        Assert.Contains("#40 Bot casts Goblin Guide.", text);
        Assert.Contains("you: life 20->18", text);
        Assert.Contains("+ opp #4 Goblin Guide 2/2", text);
        Assert.Contains("- you #1 Grizzly Bears -> Graveyard", text);
        Assert.Contains("~ you #2 Hill Giant 3/3 T dmg2", text);
        Assert.Contains("hand: +Island #12 -Shock #10", text);
        Assert.Contains("auto-answered for you: pass x2", text);
        // What didn't change isn't told.
        Assert.DoesNotContain("Llanowar Elves", text);
        Assert.DoesNotContain("opp:", text);
    }

    [Fact]
    public void The_first_decision_shows_the_whole_board_and_later_ones_what_changed()
    {
        var session = new PlaytestSession("m", 0, Path.Combine(Path.GetTempPath(), "MTGDuelTests", Guid.NewGuid().ToString("N")));
        var prompt = new PromptView(1, 0, "action", "Your main phase.", Actions: [new ActionOption(0, "pass", null, "Pass"), new ActionOption(1, "cast", 10, "Cast Shock")]);
        var first = View(1, "Main1", [Player(0, "Me", 20), Player(1, "Bot", 20)], Creature(1, "Grizzly Bears", 0, 2, 2));
        var board = session.Render(first, prompt, [], 1, full: false);
        Assert.StartsWith("BOARD", board);
        Assert.Contains("DECISION seq=1 action: Your main phase.", board);
        Assert.Contains(" 1: Cast Shock", board);
        Assert.Contains("answer: index", board);

        var second = View(1, "Main1", [Player(0, "Me", 17), Player(1, "Bot", 20)], Creature(1, "Grizzly Bears", 0, 2, 2));
        var delta = session.Render(second, prompt with { Seq = 2 }, [], 1, full: false);
        Assert.DoesNotContain("BOARD", delta);
        Assert.Contains("you: life 20->17", delta);
        Assert.DoesNotContain("Grizzly Bears", delta);
        Assert.StartsWith("BOARD", session.Render(second, prompt with { Seq = 3 }, [], 1, full: true));
    }

    // Batch 1028: two playtesters lost to the opponent's combat damage, auto-passed through, and read "GAME OVER" with no cause.
    [Fact]
    public void The_end_of_a_game_shows_the_log_lines_not_seen_yet()
    {
        var session = new PlaytestSession("m", 0, Path.Combine(Path.GetTempPath(), "MTGDuelTests", Guid.NewGuid().ToString("N")));
        var prompt = new PromptView(1, 0, "action", "Your main phase.", Actions: [new ActionOption(0, "pass", null, "Pass")]);
        var seen = new LogLine(1, 9, "cast", "You cast Shock.");
        session.Render(View(9, "Main1", [Player(0, "Me", 7), Player(1, "Bot", 20)]), prompt, [seen], 1, full: false);

        var final = session.Final([seen, new LogLine(2, 10, "damage", "Goblin Guide deals 7 damage to you."), new LogLine(3, 10, "lose", "You lose the game.")], 1);

        Assert.Contains("#2 Goblin Guide deals 7 damage to you.", final);
        Assert.Contains("#3 You lose the game.", final);
        Assert.DoesNotContain("Shock", final);
    }

    [Fact]
    public void A_stretch_ends_after_its_turns_and_the_next_one_begins_with_the_whole_board()
    {
        var session = new PlaytestSession("m", 0, Path.Combine(Path.GetTempPath(), "MTGDuelTests", Guid.NewGuid().ToString("N"))) { StretchTurns = 2 };
        var prompt = new PromptView(1, 0, "action", "Your main phase.", Actions: [new ActionOption(0, "pass", null, "Pass"), new ActionOption(1, "cast", 10, "Cast Shock")]);
        var view = View(3, "Main1", [Player(0, "Me", 20), Player(1, "Bot", 20)]);
        Assert.False(session.StretchDone(3));
        session.Render(view, prompt, [], 1, full: false);
        Assert.False(session.StretchDone(4));
        Assert.StartsWith("t3", session.Render(view, prompt, [], 1, full: false));
        Assert.True(session.StretchDone(5));
        // The next stretch starts here, and its first decision shows the whole board.
        Assert.False(session.StretchDone(5));
        Assert.StartsWith("BOARD", session.Render(view, prompt, [], 1, full: false));
        Assert.False(new PlaytestSession("m", 0, Path.GetTempPath()).StretchDone(99));
    }

    [Fact]
    public void Decisions_with_one_possible_answer_are_answered_for_the_playtester()
    {
        var pass = new ActionOption(0, "pass", null, "Pass");
        var mana = new ActionOption(1, "mana", 5, "Add {G}.", AutoPay: true);
        Assert.Equal(0, AutoAnswer.Trivial(new PromptView(1, 0, "action", "", Actions: [pass, mana]))?.Answer.Index);
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "action", "", Actions: [pass, new ActionOption(2, "cast", 9, "Cast Shock")])));
        Assert.Equal("chose \"Draw\"", AutoAnswer.Trivial(new PromptView(1, 0, "choose", "", Choices: ["Draw"]))?.Why);
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "choose", "", Choices: ["Draw", "Discard"])));
        Assert.Equal(3, AutoAnswer.Trivial(new PromptView(1, 0, "number", "", Min: 3, Max: 3))?.Answer.Number);
        TargetView[] two = [new(7, null), new(8, null)];
        Assert.Equal(2, AutoAnswer.Trivial(new PromptView(1, 0, "targets", "", Candidates: two, Min: 2, Max: 2))?.Answer.Targets.Count);
        // A spell's targets may still be backed out of, and a real choice stays the player's.
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "targets", "", Candidates: two, Min: 2, Max: 2, Cancelable: true)));
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "targets", "", Candidates: two, Min: 1, Max: 1)));
        Assert.NotNull(AutoAnswer.Trivial(new PromptView(1, 0, "attackers", "", Attackers: [])));
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "attackers", "", Attackers: [4])));
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "mulligan", "")));
        Assert.Null(AutoAnswer.Trivial(new PromptView(1, 0, "yesno", "")));
    }

    static CardDefinition Card(string name, int power, int toughness, params string[] keywords) =>
        new(name, ManaCost.Parse("{1}{G}"), [], ["Creature"], [], power, toughness, null, [], [.. keywords], [Color.Green]);

    static CardDefinition Land() => new("Forest", ManaCost.Parse(""), ["Basic"], ["Land"], ["Forest"], null, null, null, [], [], []);

    static (GameState State, IReadOnlyList<GameEvent> Log) Game(params GameObject[] battlefield)
    {
        var deck = new Deck("A", [.. Enumerable.Repeat(Land(), 20)]);
        var game = MTGEngine.Core.Game.Start([deck, deck with { PlayerName = "B" }], [new PassiveAgent(), new PassiveAgent()], seed: 1, shuffle: false);
        var state = game.State;
        foreach (var obj in battlefield)
            state = state with { Objects = state.Objects.SetItem(obj.Id, obj) };
        return (state, game.Log);
    }

    static GameObject On(int id, CardDefinition card, int damage = 0) => new(new ObjectId(id), card, new PlayerId(0), new PlayerId(0), Zone.Battlefield, Damage: damage);

    [Fact]
    public void A_creature_with_no_toughness_left_at_priority_is_found_once_and_with_high_confidence()
    {
        var (state, log) = Game(On(900, Card("Shrunken", 1, 0)));
        var monitor = new InvariantMonitor();
        var told = new List<InvariantFinding>();
        monitor.Found = told.Add;
        monitor.Inspect(state, log, atPriority: true, gameNumber: 1);
        monitor.Inspect(state, log, atPriority: true, gameNumber: 1);
        var finding = Assert.Single(told);
        Assert.Equal("sba-zero-toughness", finding.Check);
        Assert.Equal(Invariants.High, finding.Confidence);
        Assert.Equal(["Shrunken"], finding.Cards);
    }

    [Fact]
    public void State_based_checks_wait_for_priority_and_spare_what_the_rules_allow()
    {
        var (state, log) = Game(On(900, Card("Shrunken", 1, 0)), On(901, Card("Hurt", 2, 2), damage: 2), On(902, Card("Tough", 2, 2, "Indestructible"), damage: 5), On(903, Card("Fine", 2, 2), damage: 1));
        Assert.Empty(Invariants.Check(state, log, log.Count, atPriority: false, game: 1));
        var found = Invariants.Check(state, log, log.Count, atPriority: true, game: 1).ToList();
        Assert.Equal(["sba-zero-toughness", "sba-lethal-damage"], found.Select(x => x.Check));
        Assert.Equal(Invariants.Medium, found[1].Confidence);
        Assert.Equal([901], found[1].Objects);
    }

    [Fact]
    public void A_card_listed_in_two_zones_is_found()
    {
        var (state, log) = Game();
        var p0 = state.Player(new PlayerId(0));
        var card = p0.Hand[0];
        state = state with { Players = state.Players.SetItem(0, p0 with { Graveyard = p0.Graveyard.Add(card) }) };
        Assert.Contains(Invariants.Check(state, log, log.Count, atPriority: false, game: 1), x => x.Check == "zone-listed-twice" && x.Objects.Contains(card.Value));
        Assert.Empty(Invariants.Check(Game().State, log, log.Count, atPriority: true, game: 1));
    }

    [Fact]
    public void A_playtest_report_must_cite_a_log_index_the_cards_and_expected_against_actual()
    {
        static bool Known(string name) => name is "Lightning Bolt" or "Grizzly Bears";
        Assert.Null(ReportCheck.Problems("engine", "Lightning Bolt deals no damage", 12, ["Lightning Bolt"], "3 damage", "none", 100, Known));
        var problems = ReportCheck.Problems("engine", "Bolt", null, [], "", null, 100, Known);
        Assert.Contains("logIndex", problems);
        Assert.Contains("cards", problems);
        Assert.Contains("expected", problems);
        Assert.Contains("actual", problems);
        Assert.Contains("isn't in this game's log", ReportCheck.Problems("engine", "x", 100, ["Lightning Bolt"], "a", "b", 100, Known));
        Assert.Contains("no card named \"Lightning Blot\"", ReportCheck.Problems("engine", "x", 5, ["Lightning Blot"], "a", "b", 100, Known));
        // A bot report needn't name cards.
        Assert.Null(ReportCheck.Problems("bot", "Search attacks into a bigger blocker", 5, [], "hold back", "attacked", 100, Known));
        Assert.Equal(["Jace, the Mind Sculptor", "Brainstorm"], ReportCheck.Cards("Jace, the Mind Sculptor; Brainstorm"));
    }

    [Fact]
    public void A_report_like_one_already_open_is_flagged_but_an_addressed_one_isnt()
    {
        BugReportSummary Filed(string title, string status = BugReports.Open) => new("r.json", title, "engine", "m", 1, 3, DateTime.UtcNow, Status: status);
        var open = Filed("Lightning Bolt: deals no damage to a creature");
        var other = Filed("Counterspell doesn't counter");
        Assert.Equal([open], ReportCheck.Duplicates("Lightning Bolt deals no damage", ["Lightning Bolt"], [open, other]));
        Assert.Empty(ReportCheck.Duplicates("Lightning Bolt deals no damage", ["Lightning Bolt"], [Filed(open.Title, BugReports.Addressed)]));
        Assert.Empty(ReportCheck.Duplicates("Lightning Bolt can't target planeswalkers", ["Lightning Bolt"], [Filed("Lightning Bolt: deals no damage to a creature")]));
    }
}
