namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Any of several characteristics being just so much: "with power, toughness, or mana value 4", "with mana value, power, or toughness equal to the chosen number".</summary>
/// <exampledoc>Talion, the Kindly Lord</exampledoc>
/// <examplecapture>with mana value, power, or toughness equal to the chosen number</examplecapture>
[Dependent]
public class CharacteristicsEqualTo : Glyph
{
    public override Nib[] Nibs => ["with", Prop(Characteristics), Prop(Value)];

    public ManyOf<Characteristic> Characteristics { get; set; }
    public OneOf<Quantity?, ChosenAmount?> Value { get; set; }
}
