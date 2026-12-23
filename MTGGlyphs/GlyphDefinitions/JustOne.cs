namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"one", of the cards just revealed or looked at, with the group unsaid: "put one into your hand and exile the rest".</summary>
/// <exampledoc>Eye of Yawgmoth</exampledoc>
/// <examplecapture>one</examplecapture>
[Dependent]
public class JustOne : Glyph
{
    public override Nib[] Nibs => ["one"];
}
