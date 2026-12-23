namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of things an earlier step acted on, as a condition: "eight or more cards were returned to your hand this way", "no creature cards were revealed this way".</summary>
/// <exampledoc>Long Rest</exampledoc>
/// <examplecapture>eight or more cards were returned to your hand this way</examplecapture>
[Dependent]
public class CountedThisWay : Glyph
{
    public override Nib[] Nibs => [Prop(Count), Prop(Qualifiers), Prop(Kind), Alt("were", "are"), Prop(Action), "this way"];

    public OneOf<AtLeastCount, NoneCount> Count { get; set; }

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public OneOf<PluralKind, CardsNoun?> Kind { get; set; }

    public ThisWayAction Action { get; set; }
}
