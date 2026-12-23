namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card in your graveyard with others above it: "this card is in your graveyard with three or more creature cards above it", "… with a creature card directly above it".</summary>
/// <exampledoc>Nether Shadow</exampledoc>
/// <examplecapture>this card is in your graveyard with three or more creature cards above it</examplecapture>
[Dependent]
public class InGraveyardUnder : Glyph
{
    public override Nib[] Nibs => [Prop(Card), "is in your graveyard with", Prop(Count), Pattern("creature cards?"), Prop(Directly), "above it"];

    public OneOf<This, ThisCreature> Card { get; set; }

    public OneOf<AtLeastCount, Quantity?> Count { get; set; }

    [Optional]
    [RegexPattern("directly")]
    public bool Directly { get; set; }
}
