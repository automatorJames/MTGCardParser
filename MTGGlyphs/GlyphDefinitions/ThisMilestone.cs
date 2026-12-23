namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What has become of this permanent: "you pay this enchantment's cumulative upkeep", "this creature's echo cost is paid".</summary>
/// <exampledoc>Hibernation's End</exampledoc>
/// <examplecapture>you pay this enchantment's cumulative upkeep</examplecapture>
[Dependent]
public class ThisMilestone : Glyph
{
    public override Nib[] Nibs => [Prop(Event)];

    public MilestoneOfThis Event { get; set; }
}
