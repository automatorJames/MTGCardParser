namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A vote between two named options, as what the voters do: "votes for death or torture", "secretly votes for fellowship or aid, then those votes are revealed" (after "each player", and "starting with you," before it, <see cref="StartingWithYou"/>). What the vote does follows, read by VoteOutcome and <see cref="VotesFor"/>.</summary>
/// <exampledoc>Tyrant's Choice</exampledoc>
/// <examplecapture>votes for death or torture</examplecapture>
[Dependent]
public class PlayersVote : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Secretly), "votes for", Pattern(@"(?!(?:a|an|the|each|for|if|you|it|this|that)\b)\p{Ll}+(?: (?!(?:or|gets|votes?)\b)\p{Ll}+){0,2}"), "or", Pattern(@"(?!(?:a|an|the|each|for|if|you|it|this|that)\b)\p{Ll}+(?: (?!(?:or|gets|votes?)\b)\p{Ll}+){0,2}"), Prop(Revealed)];

    [Optional]
    [RegexPattern("secretly")]
    public bool? Secretly { get; set; }
    [Optional]
    public VotesRevealed Revealed { get; set; }
}
