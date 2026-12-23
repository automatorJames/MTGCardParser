namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What lands are as well: "are 1/1 black creatures that are still lands".</summary>
/// <exampledoc>Kormus Bell</exampledoc>
/// <examplecapture>are 1/1 black creatures that are still lands</examplecapture>
public class AreStillLands : Glyph, IPredicate
{
    public override Nib[] Nibs => ["are", Prop(Stats), Prop(Colors), Prop(Subtypes), Plural(Prop(Types)), "that are still", Plural(Prop(Kept))];

    public PowerToughness Stats { get; set; }
    [Optional]
    public OneOf<ManyOf<ManaColor>, ManaColor?> Colors { get; set; }
    [Optional]
    [JoinedBy(Joiner.Space)]
    public CompoundOf<CreatureType> Subtypes { get; set; }
    [JoinedBy(Joiner.Space)]
    public CompoundOf<CardType> Types { get; set; }
    public CardType Kept { get; set; }
}
