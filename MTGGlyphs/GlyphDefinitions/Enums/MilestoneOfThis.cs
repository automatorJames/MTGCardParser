namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What can become of this permanent or card, beside what happens to any: "you pay this enchantment's cumulative upkeep".</summary>
/// <exampledoc>Hibernation's End</exampledoc>
/// <examplecapture>you pay this enchantment's cumulative upkeep</examplecapture>
public enum MilestoneOfThis
{
    [RegexPattern("you pay this (creature|enchantment)'s cumulative upkeep")]
    CumulativeUpkeepPaid,
    [RegexPattern("a player doesn't pay this (creature|enchantment)'s cumulative upkeep")]
    CumulativeUpkeepNotPaid,
    [RegexPattern("this creature's echo cost is paid")]
    EchoPaid,
    [RegexPattern("you sacrifice this creature while casting a spell with emerge")]
    SacrificedForEmerge,
    [RegexPattern("this creature is exiled from the battlefield while you're activating a craft ability")]
    ExiledFromBattlefieldWhileCrafting,
    [RegexPattern("you remove a time counter from this card while it's exiled")]
    TimeCounterRemovedWhileExiled,
    [RegexPattern("the last time counter is removed from this card while it's exiled")]
    LastTimeCounterRemovedWhileExiled
}
