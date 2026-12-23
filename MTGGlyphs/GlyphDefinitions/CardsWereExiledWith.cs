namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How many cards something has exiled: "a card is exiled with this land", "three or more cards have been exiled with this artifact".</summary>
/// <exampledoc>Colfenor's Urn</exampledoc>
/// <examplecapture>three or more cards have been exiled with this artifact</examplecapture>
[Dependent]
public class CardsWereExiledWith : Glyph
{
    public override Nib[] Nibs => [Prop(Count), Plural("card"), Alt("is", "are", "have been", "has been"), "exiled with", Prop(Source)];

    public OneOf<AtLeastCount, OneArticle?> Count { get; set; }

    public OneOf<ThisCreature, This, It> Source { get; set; }
}
