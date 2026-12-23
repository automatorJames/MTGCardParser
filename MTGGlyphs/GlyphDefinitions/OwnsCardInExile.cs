namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card of a player's being in exile: "you own a card in exile", "an opponent owns a card in exile", "you own a card in exile that has an adventure".</summary>
/// <exampledoc>Dreadlight Monstrosity</exampledoc>
/// <examplecapture>you own a card in exile</examplecapture>
[Dependent]
public class OwnsCardInExile : Glyph
{
    public override Nib[] Nibs => [Prop(Owner), Alt("own", "owns"), Prop(Card), "in exile", Prop(Narrowed)];

    public WhichPlayer Owner { get; set; }

    public OneOf<NarrowedCard, IndefiniteCard> Card { get; set; }

    [Optional]
    public ThatHasAnAdventure Narrowed { get; set; }
}
