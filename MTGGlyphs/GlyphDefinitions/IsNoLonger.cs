namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Are no longer snow", "is no longer suspected", "become no longer suspected" after "you may have it".</summary>
/// <exampledoc>Melting</exampledoc>
/// <examplecapture>are no longer snow</examplecapture>
public class IsNoLonger : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Alt("is", "are", "becomes", "become"), "no longer", Prop(Aspect)];

    public CardAspect Aspect { get; set; }
}
