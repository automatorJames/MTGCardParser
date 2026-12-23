namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player controlling a number of permanents that have something in common, as a condition: "you control three or more lands with the same name", "you control at least two creatures that share a creature type" - the most of them that share one.</summary>
/// <exampledoc>Endless Atlas</exampledoc>
/// <examplecapture>you control three or more lands with the same name</examplecapture>
[Dependent]
public class ControlsSharingCondition : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("controls?"), Prop(Count), Prop(Qualifiers), Prop(Kind), Prop(Sharing)];

    public WhichPlayer Player { get; set; }
    public OneOf<AtLeastCount, AtLeastQuantity> Count { get; set; }
    [Optional]
    public QualifierWords Qualifiers { get; set; }
    public PluralKind Kind { get; set; }
    public GroupSharing Sharing { get; set; }
}
