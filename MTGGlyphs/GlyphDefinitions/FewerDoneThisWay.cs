namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Fewer things than a number, of what an earlier step did: "fewer than two cards were discarded this way".</summary>
/// <exampledoc>Skull Raid</exampledoc>
/// <examplecapture>fewer than two cards were discarded this way</examplecapture>
[Dependent]
public class FewerDoneThisWay : Glyph
{
    public override Nib[] Nibs => ["fewer than", Prop(Count), Prop(Kind), "were", Prop(Action), "this way"];

    public Quantity Count { get; set; }

    public OneOf<PluralKind, CardsNoun?> Kind { get; set; }

    public ThisWayAction Action { get; set; }
}
