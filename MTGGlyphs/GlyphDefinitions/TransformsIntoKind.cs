namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent transforming into one of a kind: "a permanent you control transforms into a non-human creature".</summary>
/// <exampledoc>Cult of the Waxing Moon</exampledoc>
/// <examplecapture>a permanent you control transforms into a non-human creature</examplecapture>
[Dependent]
public class TransformsIntoKind : Glyph
{
    public override Nib[] Nibs => [Prop(Permanent), "transforms into", Prop(Into)];

    public IndefinitePermanent Permanent { get; set; }
    public IndefinitePermanent Into { get; set; }
}
