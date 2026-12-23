namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card being one of two, each with its own article: "it's a land card or a creature card with mana value 3 or less".</summary>
/// <exampledoc>Nissa, Steward of Elements</exampledoc>
/// <examplecapture>it's a land card or a creature card with mana value less than or equal to the number of loyalty counters on nissa</examplecapture>
[Dependent]
public class ItIsEitherCard : Glyph
{
    public override Nib[] Nibs => [Prop(Card), Prop(First), "or", Prop(Second)];

    public OneOf<ItIs, ThatCardIs, ItWas> Card { get; set; }

    public IndefiniteCard First { get; set; }

    public OneOf<NarrowedCard, IndefiniteCard> Second { get; set; }
}
