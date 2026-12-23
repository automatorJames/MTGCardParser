namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A count of cards made as the spell is cast: "there are eight or more permanent cards in your graveyard as you cast this spell".</summary>
/// <exampledoc>Wail of the Forgotten</exampledoc>
/// <examplecapture>there are eight or more permanent cards in your graveyard as you cast this spell</examplecapture>
[Dependent]
public class CountedAsCast : Glyph
{
    public override Nib[] Nibs => [Prop(Counted), "as you cast this spell"];

    public CardCountCondition Counted { get; set; }
}
