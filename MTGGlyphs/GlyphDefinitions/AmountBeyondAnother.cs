namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One amount compared with another, or with a number: "that creature's power is greater than {this}'s power", "the amount of mana spent to cast it was less than its mana value", "your life total is less than your starting life total", "its toughness was less than 1".</summary>
/// <exampledoc>Unravel</exampledoc>
/// <examplecapture>the amount of mana spent to cast that spell was less than its mana value</examplecapture>
[Dependent]
public class AmountBeyondAnother : Glyph
{
    public override Nib[] Nibs => [Prop(Measured), Prop(Tense), Prop(Comparison), "than", Prop(OrEqual), Prop(Against)];

    public Amount Measured { get; set; }

    public StateTense Tense { get; set; }

    public Comparison Comparison { get; set; }

    [RegexPattern("or equal to")]
    public bool OrEqual { get; set; }

    [InPassing]
    public OneOf<Amount, Quantity?> Against { get; set; }
}
