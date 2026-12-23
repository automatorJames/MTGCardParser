namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two exceptions to a copy's values with a comma between them: "except it's 1/1, and it's a spirit in addition to its other types".</summary>
/// <exampledoc>Saw in Half</exampledoc>
/// <examplecapture>except it's 1/1, and it's a spirit in addition to its other types</examplecapture>
[Dependent]
public class CopyChangesAfterComma : Glyph
{
    public override Nib[] Nibs => [Prop(First), ",", Prop(Second)];

    public OneOf<CopyLegendary, CopyIsDescribed, CopyHasAbility, CopyRenamed> First { get; set; }

    public OneOf<CopyIsDescribed, CopyNotLegendaryTail, CopyKeywordTail, CopyQuotedTail> Second { get; set; }
}
