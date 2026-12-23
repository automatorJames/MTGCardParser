namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A targeted card among those this exiled: "target creature card exiled with this artifact".</summary>
/// <exampledoc>Dino DNA</exampledoc>
/// <examplecapture>target creature card exiled with this artifact</examplecapture>
[Dependent]
[Referent]
public class TargetCardExiledWithThis : Glyph
{
    public override Nib[] Nibs => [Prop(UpToOne), "target", Prop(Qualifiers), "card exiled with", Prop(Source)];

    [RegexPattern("up to one")]
    public bool UpToOne { get; set; }

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    [InPassing]
    public OneOf<ThisCreature, This, ShortNameObject, It> Source { get; set; }
}
