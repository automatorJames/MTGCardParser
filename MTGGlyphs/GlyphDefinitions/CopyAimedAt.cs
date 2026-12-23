namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What the copy just made of a spell or ability targets, said and not chosen: "the copy targets that token", "the copy targets {this}".</summary>
/// <exampledoc>Frontline Heroism</exampledoc>
/// <examplecapture>the copy targets that token</examplecapture>
public class CopyAimedAt : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["the copy targets", Prop(Target)];

    public OneOf<ThatToken, This> Target { get; set; }
}
