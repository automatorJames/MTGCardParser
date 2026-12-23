namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Equal to that creature's power and toughness": both, or one, of what another object has.</summary>
/// <exampledoc>Eldrazi Mimic</exampledoc>
/// <examplecapture>equal to that creature's power and toughness</examplecapture>
[Dependent]
public class StatsOfObject : Glyph
{
    public override Nib[] Nibs => ["equal to", Prop(Object), Prop(Stat)];

    public OneOf<Its, ObjectPossessive, TargetPossessive> Object { get; set; }
    public PowerAndOrToughness Stat { get; set; }
}
