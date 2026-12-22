namespace MTGEngine.Tests;

public sealed class ClosedBlockerTests
{
    [Fact]
    public void ReportsOnlyUnsupportedLinesMissingFromTheLoweringList()
    {
        var report = new InterpretReport();
        report.Add(new CardRules("Sample", "Creature", [
            new LineRules(1, "flying", [new KeywordLine([new KeywordInstance("Flying")])], []),
            new LineRules(2, "unknown keyword", [new KeywordLine([new KeywordInstance("UnknownKeyword")])], []),
            new LineRules(3, "unmatched", [new OpaqueAbility("unmatched", "Unmatched")], ["Unmatched"])
        ]));

        Assert.Equal(("Sample", "unknown keyword"), Assert.Single(report.ClosedBlockers));
    }
}
