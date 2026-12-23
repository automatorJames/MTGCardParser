namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A die roll with something added to what comes up: "roll a d20 and add the total mana value of those cards", "roll a d20 and add the number of cards in your hand".</summary>
/// <exampledoc>Song of Inspiration</exampledoc>
/// <examplecapture>roll a d20 and add the total mana value of those cards</examplecapture>
public class RollAndAdd : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["roll", Prop(Count), Prop(Die), "and add", Prop(Added)];

    public Quantity Count { get; set; }

    public DieSize Die { get; set; }

    public Amount Added { get; set; }
}
