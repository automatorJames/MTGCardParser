namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Everything a step before acted on: "the creatures sacrificed this way", "all cards revealed this way".</summary>
/// <exampledoc>Reign of the Pit</exampledoc>
/// <examplecapture>the creatures sacrificed this way</examplecapture>
[Dependent]
public class AllAffectedThisWay : Glyph
{
    public override Nib[] Nibs => [Opt(Alt("the", "all")), Prop(Affected)];

    public AffectedThisWay Affected { get; set; }
}
