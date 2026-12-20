namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Starting with you, each player votes for …": the order of a vote, the controller first. It changes nothing two players can see, so it lowers to the vote alone.</summary>
/// <exampledoc>Tyrant's Choice</exampledoc>
/// <examplecapture>starting with you, each player votes for death or torture</examplecapture>
public class StartingWithYou : Glyph
{
    public override Nib[] Nibs => ["starting with you", ",", Prop(Voters), Prop(Vote)];

    public Subject Voters { get; set; }
    public OneOf<PlayersVote, PlayersVoteForObject> Vote { get; set; }
}
