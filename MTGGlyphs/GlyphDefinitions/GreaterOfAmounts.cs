namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The larger of two amounts: "the number of zombies you control or the number of zombie cards in your graveyard, whichever is greater", "the amount of life you gained this turn or the amount of life you lost this turn, whichever is greater".</summary>
/// <exampledoc>Prophet of the Scarab</exampledoc>
/// <examplecapture>the number of zombies you control or the number of zombie cards in your graveyard, whichever is greater</examplecapture>
[Dependent]
public class GreaterOfAmounts : Glyph
{
    public override Nib[] Nibs => [Prop(First), "or", Prop(Second), ", whichever is greater"];

    public Amount First { get; set; }
    public Amount Second { get; set; }
}
