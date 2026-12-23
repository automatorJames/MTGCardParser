namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two effects joined by ", and", each a clause of its own: "tap up to one target creature you don't control, and that creature doesn't untap during its controller's next untap step". Tried after the glyphs that know more about what they join, as <see cref="ThreeStepSequence"/> is.</summary>
/// <exampledoc>Winterthorn Blessing</exampledoc>
/// <examplecapture>tap up to one target creature you don't control, and that creature doesn't untap during its controller's next untap step</examplecapture>
[YieldsTo(typeof(Glyph), typeof(WhereXIs))]
public class AlsoDone : Glyph
{
    public override Nib[] Nibs => [Prop(First), ", and", Prop(Second)];

    public DynamicGlyph First { get; set; }
    public DynamicGlyph Second { get; set; }
}
