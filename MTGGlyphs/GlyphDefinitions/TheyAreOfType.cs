namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What several objects are besides what they were: "they're zombies in addition to their other types", "they're black zombies in addition to their other colors and types".</summary>
/// <exampledoc>Afterlife from the Loam</exampledoc>
/// <examplecapture>they're zombies in addition to their other types</examplecapture>
[YieldsTo(typeof(SubjectDoes))]
public class TheyAreOfType : Glyph
{
    public override Nib[] Nibs => [Pattern("(they're|they are)"), Prop(Kind), "in addition to their other", Prop(Scope), Prop(Duration)];

    public OneOf<ColoredKind, PluralKind, TypeDesignation?, DescribedKinds> Kind { get; set; }

    public OtherTypesScope Scope { get; set; }

    [Optional]
    public EffectDuration Duration { get; set; }
}
