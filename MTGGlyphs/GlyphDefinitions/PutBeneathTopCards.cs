namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"put target nonland permanent into its owner's library just beneath the top x cards of that library": the permanent goes into its owner's library with x cards above it (at the bottom when the library has fewer).</summary>
/// <exampledoc>Unexpectedly Absent</exampledoc>
/// <examplecapture>put target nonland permanent into its owner's library just beneath the top x cards of that library</examplecapture>
public class PutBeneathTopCards : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["put", Prop(Moved), "into its owner's library just beneath the top x cards of that library"];

    public OneOf<It, PermanentPhrase> Moved { get; set; }
}
