namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a granted keyword's cost is: "the flashback cost is equal to its mana cost", "the flashback cost is equal to that card's mana cost" (Snapcaster Mage and its kin), "its flashback cost is equal to its mana cost" (Return the Past).</summary>
/// <exampledoc>Snapcaster Mage</exampledoc>
/// <examplecapture>the flashback cost is equal to its mana cost</examplecapture>
public class GrantedKeywordCost : Glyph
{
    public override Nib[] Nibs => [Alt("the", "its"), Prop(Keyword), "cost is equal to", Prop(Card), "mana cost", Prop(Reduced)];

    public Keyword Keyword { get; set; }
    public OneOf<Its, ObjectPossessive> Card { get; set; }

    [Optional]
    public ReducedBy Reduced { get; set; }
}
