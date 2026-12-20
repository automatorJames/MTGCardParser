namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Things counted about players: their counters ("experience counters you have"), votes ("truth votes"), or the players themselves ("opponents who voted for a choice you didn't vote for").</summary>
[Dependent]
public class PlayerTally : GlyphOneOf
{
    public PlayersCounters Counters { get; set; }
    public VotesFor Votes { get; set; }
    public CountedPlayersWho PlayersWho { get; set; }
}
