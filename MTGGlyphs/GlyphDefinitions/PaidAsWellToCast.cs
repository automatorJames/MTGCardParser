namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is done besides paying for a spell to cast it a special way: "if you behold a dragon as an additional cost to cast it".</summary>
/// <exampledoc>Molten Exhale</exampledoc>
/// <examplecapture>if you behold a dragon as an additional cost to cast it</examplecapture>
[Dependent]
public class PaidAsWellToCast : Glyph
{
    public override Nib[] Nibs => ["if you", Prop(Cost), "as an additional cost to cast it"];

    public Cost Cost { get; set; }
}
