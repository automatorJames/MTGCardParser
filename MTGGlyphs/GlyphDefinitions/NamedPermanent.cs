namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent's name, as a condition or a search says it: "a creature named keimi". A name with a comma in it isn't read here, since what follows a comma is mostly the sentence going on.</summary>
/// <exampledoc>Tatsunari, Toad Rider</exampledoc>
/// <examplecapture>named keimi</examplecapture>
[Dependent]
public class NamedPermanent : Glyph
{
    public override Nib[] Nibs => ["named", Pattern(@"[a-z][a-z'\-]*(?: (?!(?:or|and|if|unless|with|that|from|into|onto|to|in|is|are|you|attached|can't|can|get|gets|gain|gains|has|have)\b)[a-z'\-]+)*")];
}
