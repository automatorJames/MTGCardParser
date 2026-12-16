using Xunit;
using System.Text.Json.Nodes;
using MTGDuel.Server.Logs;

namespace MTGDuel.Tests;

/// <summary>
/// The report history the dialog shows: each report open or addressed, a player's edit of their words, and an edit of an
/// addressed report opening it again with what was done kept as history.
/// </summary>
public sealed class BugReportHistoryTests : IDisposable
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgduel-report-history-" + Guid.NewGuid().ToString("N"));

    public BugReportHistoryTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    string File(string title = "Bot attacked into a bigger blocker")
    {
        var report = new JsonObject { ["title"] = title, ["description"] = "It had no mana up.", ["category"] = BugReportKinds.Bot, ["position"] = new JsonObject { ["matchId"] = "m1", ["gameNumber"] = 1, ["turn"] = 4 } };
        return BugReports.Write(_folder, report, "m1", 1, 4, null).File;
    }

    [Fact]
    public void A_new_report_is_open_and_listed_with_its_words()
    {
        var file = File();
        var listed = Assert.Single(BugReports.List(_folder));
        Assert.Equal(file, listed.File);
        Assert.Equal(BugReports.Open, listed.Status);
        Assert.Equal("It had no mana up.", listed.Description);
        Assert.Null(listed.Resolution);
    }

    [Fact]
    public void Marking_addressed_records_what_was_done()
    {
        var file = File();
        var set = BugReports.SetStatus(_folder, file, BugReports.Addressed, "Bot no longer attacks into a bigger blocker");
        Assert.Equal(BugReports.Addressed, set.Status);
        Assert.Equal(BugReports.Addressed, Assert.Single(BugReports.List(_folder)).Status);
        Assert.Equal("Bot no longer attacks into a bigger blocker", set.Resolution);
    }

    [Fact]
    public void Editing_an_open_report_changes_its_words_and_leaves_it_open()
    {
        var file = File();
        var edited = BugReports.Edit(_folder, file, new BugReportEdit("Bot attacked badly", "Into a 4/3 double striker.", "Interface"));
        Assert.Equal("Bot attacked badly", edited.Title);
        Assert.Equal("Into a 4/3 double striker.", edited.Description);
        Assert.Equal(BugReportKinds.Interface, edited.Category);
        Assert.Equal(BugReports.Open, edited.Status);
        Assert.NotNull(edited.UpdatedUtc);
    }

    [Fact]
    public void Editing_an_addressed_report_reopens_it_keeping_the_resolution_as_history()
    {
        var file = File();
        BugReports.SetStatus(_folder, file, BugReports.Addressed, "Fixed in round 890");
        var edited = BugReports.Edit(_folder, file, new BugReportEdit("Bot attacked into a bigger blocker", "Still happens.", "bot"));
        Assert.Equal(BugReports.Reopened, edited.Status);
        Assert.Null(edited.Resolution);
        Assert.Null(edited.ReopenNote);
        var node = JsonNode.Parse(System.IO.File.ReadAllText(Path.Combine(_folder, file)))!;
        Assert.Equal("Fixed in round 890", (string)node["history"]![0]!["resolution"]);
        Assert.Equal(BugReports.Addressed, (string)node["history"]![0]!["fromStatus"]);
    }

    [Fact]
    public void Reopening_carries_an_optional_note()
    {
        var file = File();
        BugReports.SetStatus(_folder, file, BugReports.Addressed, null);
        var edited = BugReports.Edit(_folder, file, new BugReportEdit("Bot attacked into a bigger blocker", "It had no mana up.", "bot", BugReports.Reopened, "  Saw it again on turn 6 with a first striker.  "));
        Assert.Equal(BugReports.Reopened, edited.Status);
        Assert.Equal("Saw it again on turn 6 with a first striker.", edited.ReopenNote);
        var node = JsonNode.Parse(System.IO.File.ReadAllText(Path.Combine(_folder, file)))!;
        Assert.Equal("Saw it again on turn 6 with a first striker.", (string)node["history"]![0]!["note"]);
        // Editing the words again keeps it reopened, and its note.
        var again = BugReports.Edit(_folder, file, new BugReportEdit("Bot attacked badly", "It had no mana up.", "bot"));
        Assert.Equal(BugReports.Reopened, again.Status);
        Assert.Equal("Saw it again on turn 6 with a first striker.", again.ReopenNote);
    }

    [Fact]
    public void A_report_can_be_marked_not_a_bug_and_reopened_from_there()
    {
        var file = File();
        var notABug = BugReports.Edit(_folder, file, new BugReportEdit("Bot attacked into a bigger blocker", "It had no mana up.", "bot", BugReports.NotABug));
        Assert.Equal(BugReports.NotABug, notABug.Status);
        Assert.Equal(BugReports.NotABug, BugReports.SetStatus(_folder, file, BugReports.NotABug, "It was dead on board").Status);
        Assert.Equal("It was dead on board", Assert.Single(BugReports.List(_folder)).Resolution);
        var reopened = BugReports.Edit(_folder, file, new BugReportEdit("Bot attacked into a bigger blocker", "It had no mana up.", "bot", BugReports.Reopened));
        Assert.Equal(BugReports.Reopened, reopened.Status);
        Assert.Null(reopened.ReopenNote);
    }

    [Fact]
    public void Only_a_closed_report_can_be_reopened()
    {
        var file = File();
        Assert.Throws<ArgumentException>(() => BugReports.Edit(_folder, file, new BugReportEdit("t", "d", "bot", BugReports.Reopened)));
        Assert.Equal(BugReports.Open, Assert.Single(BugReports.List(_folder)).Status);
    }

    [Fact]
    public void Edits_and_status_refuse_what_isnt_a_report_here()
    {
        File();
        Assert.Null(BugReports.Edit(_folder, "missing.json", new BugReportEdit("t", "d", "bot")));
        Assert.Null(BugReports.Edit(_folder, "..\\outside.json", new BugReportEdit("t", "d", "bot")));
        Assert.Null(BugReports.SetStatus(_folder, "missing.json", BugReports.Addressed, null));
        var file = BugReports.List(_folder)[0].File;
        Assert.Throws<ArgumentException>(() => BugReports.Edit(_folder, file, new BugReportEdit("t", "d", "nonsense")));
        Assert.Throws<ArgumentException>(() => BugReports.SetStatus(_folder, file, "closed", null));
        Assert.Throws<ArgumentException>(() => BugReports.Edit(_folder, file, new BugReportEdit("t", "d", "bot", "closed")));
    }
}
