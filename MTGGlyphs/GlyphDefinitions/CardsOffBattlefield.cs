namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards of a kind that a player owns anywhere but on the battlefield: "land cards you own that aren't on the battlefield".</summary>
/// <exampledoc>Dune Chanter</exampledoc>
/// <examplecapture>land cards you own that aren't on the battlefield</examplecapture>
[Dependent]
public class CardsOffBattlefield : Glyph
{
    public override Nib[] Nibs => [Prop(CardQualifiers), "cards you own that aren't on the battlefield"];

    [Optional]
    public QualifierWords CardQualifiers { get; set; }
}
