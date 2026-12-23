namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Mixing up the cards just put into a face-down pile, so that nobody knows which is which: "shuffle that pile".</summary>
/// <exampledoc>Ghastly Conscription</exampledoc>
/// <examplecapture>shuffle that pile</examplecapture>
public class ShuffleThePile : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["shuffle that pile"];
}
