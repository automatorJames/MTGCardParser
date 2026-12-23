namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an object isn't, after its noun: "that isn't a god", "that aren't legendary", "that isn't a demon, devil, or imp", "that aren't of the chosen type".</summary>
/// <exampledoc>Urza's Ruinous Blast</exampledoc>
/// <examplecapture>that aren't legendary</examplecapture>
[Dependent]
public class ThatIsNot : Glyph
{
    public override Nib[] Nibs => [Pattern("that (?:isn't|aren't)"), Prop(What)];

    public OneOf<ChosenAspect?, ManyOf<AspectWithArticle>, AspectWithArticle> What { get; set; }
}
