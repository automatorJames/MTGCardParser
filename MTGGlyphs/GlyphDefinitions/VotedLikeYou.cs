namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How a player voted next to you: "(each opponent who) voted for a choice you voted for", "voted for a choice you didn't vote for".</summary>
/// <exampledoc>Grudge Keeper</exampledoc>
/// <examplecapture>voted for a choice you didn't vote for</examplecapture>
[Dependent]
public class VotedLikeYou : Glyph
{
    public override Nib[] Nibs => ["voted for a choice you", Prop(Agreement)];

    public VoteAgreement Agreement { get; set; }
}

public enum VoteAgreement
{
    [RegexPattern("voted for")]
    Agreed,

    [RegexPattern("didn't vote for")]
    Differed
}
