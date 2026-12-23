namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"enchanted artifact's activated abilities": the activated abilities of what this is attached to, as what a cost change applies to.</summary>
/// <exampledoc>Power Artifact</exampledoc>
/// <examplecapture>enchanted artifact's activated abilities</examplecapture>
[Dependent]
public class AttachedsAbilities : Glyph
{
    public override Nib[] Nibs => [Prop(Holder), "'s activated abilities"];

    public EnchantedPermanent Holder { get; set; }
}
