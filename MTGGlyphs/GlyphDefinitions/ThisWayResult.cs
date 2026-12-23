namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How the effect just described came out: "you draw one or more cards this way", "you put no cards into your hand this way", "no life is lost this way".</summary>
/// <exampledoc>Transcendent Archaic</exampledoc>
/// <examplecapture>you draw one or more cards this way</examplecapture>
[Dependent]
public class ThisWayResult : Glyph
{
    public override Nib[] Nibs => [Prop(Result), "this way"];

    public ThisWayWord Result { get; set; }
}
