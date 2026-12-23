namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The one card of a kind an effect turned up: "the nonland card", "the creature card".</summary>
/// <exampledoc>Explosive Revelation</exampledoc>
/// <examplecapture>the nonland card</examplecapture>
[Dependent]
public class TheCardOfKind : Glyph
{
    public override Nib[] Nibs => ["the", Prop(Qualifiers), "card"];

    public QualifierWords Qualifiers { get; set; }
}
