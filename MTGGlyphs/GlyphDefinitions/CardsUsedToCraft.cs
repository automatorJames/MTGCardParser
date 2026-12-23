namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The exiled cards a permanent was crafted with: "the exiled cards used to craft it", "an exiled creature card used to craft {this}".</summary>
/// <exampledoc>Mastercraft Raptor</exampledoc>
/// <examplecapture>the exiled cards used to craft it</examplecapture>
[Dependent]
public class CardsUsedToCraft : Glyph
{
    public override Nib[] Nibs => [Alt("the", "an"), "exiled", Prop(CardType), Prop(Noun), "used to craft", Prop(Crafted)];

    [Optional]
    public CardType? CardType { get; set; }

    public CardsNoun Noun { get; set; }

    public OneOf<ThisCreature, This, ShortNameObject, It> Crafted { get; set; }
}
