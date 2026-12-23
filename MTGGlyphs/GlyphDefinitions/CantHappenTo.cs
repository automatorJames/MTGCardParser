namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What can't happen to a permanent: "non-human werewolves you control can't transform", "permanents can't phase in".</summary>
/// <exampledoc>Immerwolf</exampledoc>
/// <examplecapture>can't transform</examplecapture>
[Dependent]
public class CantHappenTo : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["can't", Prop(What)];

    public CantHappen What { get; set; }
}
