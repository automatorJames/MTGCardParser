namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An exemption from the legend rule: "the "legend rule" doesn't apply to permanents you control", "… to tokens you control", "… to creature tokens you control", "… to slivers you control".</summary>
/// <exampledoc>Sliver Gravemother</exampledoc>
/// <examplecapture>the "legend rule" doesn't apply to slivers you control</examplecapture>
public class LegendRuleExemption : Glyph
{
    public override Nib[] Nibs => [Alt("the \"legend rule\" doesn't apply to", "the legend rule doesn't apply to"), Prop(Permanents)];

    public Permanents Permanents { get; set; }
}
