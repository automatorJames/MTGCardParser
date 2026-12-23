namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What deals the damage a prevention effect is about, beyond one kind or one permanent: several kinds ("blue creatures and black creatures", "black sources and red sources"), others ("other creatures"), a number of targets ("x target creatures") or one a player picks ("a creature of your choice").</summary>
/// <exampledoc>Radiant Kavu</exampledoc>
/// <examplecapture>blue creatures and black creatures</examplecapture>
[Dependent]
public class DamageDealers : GlyphOneOf
{
    public ManyOf<Permanents> Kinds { get; set; }
    public ManyOf<DamageSources> Sources { get; set; }
    public SourcesOfColors OfColors { get; set; }
    public OtherPermanents Others { get; set; }
    public NamedSources Named { get; set; }
    public CountedTargets Targets { get; set; }
    public IndefinitePermanent Picked { get; set; }
}
