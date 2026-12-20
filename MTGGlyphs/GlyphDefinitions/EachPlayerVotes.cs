namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A vote with no order given: "each player secretly votes for a creature you don't control, then those votes are revealed". With the order, <see cref="StartingWithYou"/>.</summary>
/// <exampledoc>Trap the Trespassers</exampledoc>
/// <examplecapture>each player secretly votes for a creature you don't control, then those votes are revealed</examplecapture>
public class EachPlayerVotes : Glyph
{
    public override Nib[] Nibs => [Prop(Voters), Prop(Vote)];

    public Subject Voters { get; set; }
    public OneOf<PlayersVote, PlayersVoteForObject> Vote { get; set; }
}
