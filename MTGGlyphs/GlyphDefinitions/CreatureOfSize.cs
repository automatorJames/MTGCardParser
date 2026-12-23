namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature described by its power and toughness first, with its colors, kinds and abilities and what it still is or no longer is: "5/6 green treefolk creature that's still a land", "2/3 gargoyle artifact creature with flying".</summary>
/// <exampledoc>Living Terrain</exampledoc>
/// <examplecapture>5/6 green treefolk creature that's still a land</examplecapture>
[Dependent]
public class CreatureOfSize : Glyph
{
    public override Nib[] Nibs => [Prop(Stats), Prop(Colors), Prop(Subtypes), Plural(Prop(Types)), Prop(With), Prop(Kept)];

    public PowerToughness Stats { get; set; }

    [Optional]
    public OneOf<ManyOf<ManaColor>, ManaColor?> Colors { get; set; }

    [Optional]
    [JoinedBy(Joiner.Space)]
    public CompoundOf<CreatureType> Subtypes { get; set; }

    [JoinedBy(Joiner.Space)]
    public CompoundOf<CardType> Types { get; set; }

    [Optional]
    public OneOf<WithKeywords, WithAbilities> With { get; set; }

    [Optional]
    public OneOf<StillOfType, NoLongerOfKind> Kept { get; set; }
}
