namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"one or more of them": any of what was just named.</summary>
/// <exampledoc>Celes, Rune Knight</exampledoc>
/// <examplecapture>one or more of them</examplecapture>
[Dependent]
public class OneOrMoreOfThem : Glyph
{
    public override Nib[] Nibs => ["one or more of", Prop(Group)];

    public Them Group { get; set; }
}
