namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Some card, by its name or a characteristic: "a card named {this}", "a creature card with mana value 6 or greater".</summary>
/// <exampledoc>Runo Stromkirk</exampledoc>
/// <examplecapture>a creature card with mana value 6 or greater</examplecapture>
[Dependent]
public class NarrowedCard : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(Qualifiers), "card", Prop(Narrowed)];

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public OneOf<NamedThis, WithCharacteristicBound, WithKeywords, NamedCard> Narrowed { get; set; }
}
