namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Affinity for what is no single kind of permanent: "affinity for snow lands", "affinity for artifact creatures".</summary>
/// <exampledoc>Icebreaker Kraken</exampledoc>
/// <examplecapture>affinity for snow lands</examplecapture>
[Dependent]
public class AffinityForGroup : Glyph
{
    public override Nib[] Nibs => ["affinity for", Prop(Group)];

    public AffinityGroup Group { get; set; }
}
