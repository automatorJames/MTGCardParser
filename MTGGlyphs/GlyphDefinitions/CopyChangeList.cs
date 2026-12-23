namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Three exceptions to a copy's values: "except it's 1/1, it's a spirit in addition to its other types, and it has flying", "except his name is {this}, he's 4/4, and he has flying and this ability".</summary>
/// <exampledoc>Soul Separator</exampledoc>
/// <examplecapture>except it's 1/1, it's a spirit in addition to its other types, and it has flying</examplecapture>
[Dependent]
public class CopyChangeList : Glyph
{
    public override Nib[] Nibs => [Prop(First), ",", Prop(Opening), Prop(Legendary), Prop(Stats), Prop(Colors), Prop(Subtypes), Prop(Types), Prop(Additional), ",", Prop(Third)];

    public OneOf<CopyLegendary, CopyIsDescribed, CopyHasAbility, CopyRenamed> First { get; set; }

    public CopyIsAlso Opening { get; set; }

    [RegexPattern("legendary")]
    public bool Legendary { get; set; }

    [Optional]
    public PowerToughness Stats { get; set; }

    [Optional]
    public OneOf<ManyOf<ManaColor>, ManaColor?> Colors { get; set; }

    [Optional]
    [JoinedBy(Joiner.Space)]
    public CompoundOf<CreatureType> Subtypes { get; set; }

    [Optional]
    [JoinedBy(Joiner.Space)]
    public CompoundOf<CardType> Types { get; set; }

    [Optional]
    public CopyTypeAddition? Additional { get; set; }

    public OneOf<CopyIsDescribed, CopyNotLegendaryTail, CopyKeywordTail, CopyQuotedTail> Third { get; set; }
}
