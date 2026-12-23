namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent that isn't a creature, by its color, its subtype and its types: "colorless forest land", "food artifacts".</summary>
/// <exampledoc>Ashaya, Soul of the Wild</exampledoc>
/// <examplecapture>forest lands</examplecapture>
[Dependent]
public class SubtypedPermanent : Glyph
{
    public override Nib[] Nibs => [Prop(Color), Prop(Subtype), Plural(Prop(Types))];

    [Optional]
    public ManaColor? Color { get; set; }

    public OneOf<LandType?, CreatureType?> Subtype { get; set; }

    [JoinedBy(Joiner.Space)]
    public CompoundOf<CardType> Types { get; set; }
}
