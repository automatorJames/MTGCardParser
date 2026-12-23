namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card you own being in exile: "you own a card in exile".</summary>
/// <exampledoc>Dreadlight Monstrosity</exampledoc>
/// <examplecapture>you own a card in exile</examplecapture>
[Dependent]
public class OwnsCardInExile : Glyph
{
    public override Nib[] Nibs => ["you own", Prop(Card), "in exile"];

    public OneOf<NarrowedCard, IndefiniteCard> Card { get; set; }
}
