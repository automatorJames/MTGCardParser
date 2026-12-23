namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"It's not", "it isn't", "it wasn't", before the kind it isn't.</summary>
/// <exampledoc>Brass's Tunnel-Grinder</exampledoc>
/// <examplecapture>it's not</examplecapture>
[Dependent]
public class ItIsNot : Glyph
{
    public override Nib[] Nibs => [Prop(It), Pattern("(?:not|isn't|wasn't)")];

    public OneOf<ItIs, It> It { get; set; }
}
