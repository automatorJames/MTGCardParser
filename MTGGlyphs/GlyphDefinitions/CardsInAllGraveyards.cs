namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards counted across every graveyard: "there are ten or more creature cards total in all graveyards".</summary>
/// <exampledoc>Avatar of Woe</exampledoc>
/// <examplecapture>there are ten or more creature cards total in all graveyards</examplecapture>
[Dependent]
public class CardsInAllGraveyards : Glyph
{
    public override Nib[] Nibs => ["there are", Prop(Count), Prop(Qualifiers), "cards total in all graveyards"];

    public AtLeastCount Count { get; set; }

    [Optional]
    public QualifierWords Qualifiers { get; set; }
}
