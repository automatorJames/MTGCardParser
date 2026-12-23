namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell with flash if it is aimed at the right thing: "you may cast this spell as though it had flash if it targets a permanent you control".</summary>
/// <exampledoc>Flash Photography</exampledoc>
/// <examplecapture>you may cast this spell as though it had flash if it targets a permanent you control</examplecapture>
public class FlashIfTargets : Glyph
{
    public override Nib[] Nibs => ["you may cast this spell as though it had flash if it targets", Prop(Targeted)];

    public IndefinitePermanent Targeted { get; set; }
}
