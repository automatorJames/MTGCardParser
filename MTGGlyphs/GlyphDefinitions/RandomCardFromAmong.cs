namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card of a kind out of a group, by lot: "a random creature card from among them".</summary>
/// <exampledoc>Getaway Barrel</exampledoc>
/// <examplecapture>a random creature card from among them</examplecapture>
[Dependent]
public class RandomCardFromAmong : Glyph
{
    public override Nib[] Nibs => ["a random", Prop(Qualifiers), "card from", Prop(Among)];

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public AmongThem Among { get; set; }
}
