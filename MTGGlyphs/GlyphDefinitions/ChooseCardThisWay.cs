namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Choosing one of the cards the step before exiled or revealed: "choose a nonland card exiled this way".</summary>
/// <exampledoc>Author of Shadows</exampledoc>
/// <examplecapture>choose a nonland card exiled this way</examplecapture>
[YieldsTo(typeof(Choose))]
public class ChooseCardThisWay : Glyph, IPredicate
{
    public override Nib[] Nibs => [Alt("choose", "chooses"), Pattern("an?"), Prop(Qualifiers), "card", Prop(How), "this way"];

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public ThisWayAction How { get; set; }
}
