namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A vote for an object, as what the voters do: "votes for a nonland permanent you don't control" (after "each player", and "starting with you," before it). <see cref="MostVotedEffect"/> reads the result.</summary>
/// <exampledoc>Council's Judgment</exampledoc>
/// <examplecapture>votes for a nonland permanent you don't control</examplecapture>
[Dependent]
public class PlayersVoteForObject : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Secretly), "votes for", Prop(Candidate), Prop(Revealed)];

    [Optional]
    [RegexPattern("secretly")]
    public bool? Secretly { get; set; }
    public OneOf<IndefinitePermanent, IndefiniteCardInZone> Candidate { get; set; }
    [Optional]
    public VotesRevealed Revealed { get; set; }
}
