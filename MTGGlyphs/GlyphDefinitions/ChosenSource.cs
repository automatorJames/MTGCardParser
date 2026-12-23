namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"a red source of your choice", "an artifact source of your choice", "a black or red source of your choice", "a source of your choice of the chosen color": a source of damage the player picks, optionally of a color or type.</summary>
/// <exampledoc>Circle of Protection: Red</exampledoc>
/// <examplecapture>a red source of your choice</examplecapture>
[Dependent]
public class ChosenSource : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(Qualifiers), "source of your choice", Prop(Aspect), Prop(Sharing)];

    [Optional]
    public OneOf<ManyOf<TargetQualifier>, CompoundOf<TargetQualifier>> Qualifiers { get; set; }
    [Optional]
    public ChosenAspect? Aspect { get; set; }
    /// <summary>"A source of your choice that shares a color with the exiled card".</summary>
    [Optional]
    public SharesCreatureType Sharing { get; set; }
}
