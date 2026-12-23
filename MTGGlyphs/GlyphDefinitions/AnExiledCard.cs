namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card in exile told by its kind and what it carries: "an exiled creature card with a blood counter on it".</summary>
/// <exampledoc>Rayami, First of the Fallen</exampledoc>
/// <examplecapture>an exiled creature card with a blood counter on it</examplecapture>
[Dependent]
public class AnExiledCard : Glyph
{
    public override Nib[] Nibs => ["an exiled", Prop(CardType), "card", Prop(With)];

    [Optional]
    public CardType? CardType { get; set; }
    [Optional]
    public WithQualifier With { get; set; }
}
