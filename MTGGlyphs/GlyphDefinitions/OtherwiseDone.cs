namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The alternative to a condition before it, of more than one part: "otherwise, exile this saga and you may cast it this turn". <see cref="Otherwise"/> has the alternative that is one thing a subject does.</summary>
/// <exampledoc>Heaven Sent</exampledoc>
/// <examplecapture>otherwise, exile this saga and you may cast it this turn</examplecapture>
[YieldsTo(typeof(Glyph), typeof(WhereXIs))]
public class OtherwiseDone : Glyph
{
    public override Nib[] Nibs => ["otherwise,", Prop(Effect)];

    public DynamicGlyph Effect { get; set; }
}
