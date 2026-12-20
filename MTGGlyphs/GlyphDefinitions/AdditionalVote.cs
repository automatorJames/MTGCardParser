namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An extra vote in each vote: "while voting, you get an additional vote", "while voting, you may vote an additional time".</summary>
/// <exampledoc>Ballot Broker</exampledoc>
/// <examplecapture>while voting, you may vote an additional time</examplecapture>
public class AdditionalVote : Glyph
{
    public override Nib[] Nibs => ["while voting", ",", Alt("you get an additional vote", "you may vote an additional time")];
}
