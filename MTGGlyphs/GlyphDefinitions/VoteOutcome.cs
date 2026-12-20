namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A vote's result, as a condition: "death gets more votes", "torture gets more votes or the vote is tied".</summary>
/// <exampledoc>Tyrant's Choice</exampledoc>
/// <examplecapture>torture gets more votes or the vote is tied</examplecapture>
[Dependent]
public class VoteOutcome : Glyph
{
    public override Nib[] Nibs => [Pattern(@"(?!(?:a|an|the|each|for|if|you|it|this|that)\b)\p{Ll}+(?: (?!(?:or|gets|votes?)\b)\p{Ll}+){0,2}"), "gets more votes", Prop(OrTied)];
    [Optional]
    [RegexPattern("or the vote is tied")]
    public bool? OrTied { get; set; }
}
