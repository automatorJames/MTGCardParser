namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Odd or even, as it was chosen: "with mana value of the chosen quality", "without mana value of the chosen quality", "with power of the chosen quality".</summary>
/// <exampledoc>Extinction Event</exampledoc>
/// <examplecapture>with mana value of the chosen quality</examplecapture>
[Dependent]
public class OfChosenQuality : Glyph
{
    public override Nib[] Nibs => [Prop(Having), Prop(Characteristic), "of the chosen quality"];

    public HavingOrNot Having { get; set; }

    public Characteristic Characteristic { get; set; }
}
