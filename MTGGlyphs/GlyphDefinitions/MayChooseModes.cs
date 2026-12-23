namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Modes that may all be left unchosen, but not some of them: "you may choose two".</summary>
/// <exampledoc>Shadrix Silverquill</exampledoc>
/// <examplecapture>you may choose two</examplecapture>
public class MayChooseModes : Glyph, IPredicate
{
    public override Nib[] Nibs => ["you may choose", Prop(Count)];

    public ModeCount Count { get; set; }
}
