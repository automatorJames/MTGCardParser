namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards above this one in your graveyard: "three or more creature cards are above this card".</summary>
/// <exampledoc>Ashen Ghoul</exampledoc>
/// <examplecapture>three or more creature cards are above this card</examplecapture>
[Dependent]
public class CardsAreAbove : Glyph
{
    public override Nib[] Nibs => [Prop(Count), Prop(Qualifiers), "cards are above", Prop(Card)];

    public AtLeastCount Count { get; set; }

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public OneOf<This, ThisCreature> Card { get; set; }
}
