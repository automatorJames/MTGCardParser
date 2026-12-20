namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The votes one option got, as what "for each" or "the number of" counts: "time vote", "truth votes".</summary>
/// <exampledoc>Expropriate</exampledoc>
/// <examplecapture>time vote</examplecapture>
[Dependent]
public class VotesFor : Glyph
{
    public override Nib[] Nibs => [Pattern(@"(?!(?:a|an|the|each|for|if|you|it|this|that)\b)\p{Ll}+(?: (?!(?:or|gets|votes?)\b)\p{Ll}+){0,2}"), Plural("vote")];
}
