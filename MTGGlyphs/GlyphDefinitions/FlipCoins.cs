namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Flipping several coins at once: "flip three coins", "flip x coins". What came of them is counted after: "for each flip you win".</summary>
/// <exampledoc>Goblin Traprunner</exampledoc>
/// <examplecapture>flip three coins</examplecapture>
public class FlipCoins : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Pattern("flips?"), Prop(Count), "coins"];

    public Quantity Count { get; set; }
}
