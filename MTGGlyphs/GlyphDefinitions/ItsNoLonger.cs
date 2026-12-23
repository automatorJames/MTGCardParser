namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"It's no longer suspected", "they're no longer suspected".</summary>
/// <exampledoc>Airtight Alibi</exampledoc>
/// <examplecapture>it's no longer suspected</examplecapture>
public class ItsNoLonger : Glyph
{
    public override Nib[] Nibs => [Prop(It), "no longer", Prop(Aspect)];

    public ItIs It { get; set; }
    public CardAspect Aspect { get; set; }
}
