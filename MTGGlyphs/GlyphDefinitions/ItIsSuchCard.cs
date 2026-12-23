namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card being one that two things are said of, with a comma between: "it's a noncreature, nonland card".</summary>
/// <exampledoc>Druidic Satchel</exampledoc>
/// <examplecapture>it's a noncreature, nonland card</examplecapture>
[Dependent]
public class ItIsSuchCard : Glyph
{
    public override Nib[] Nibs => [Prop(Card), Pattern("an?"), Prop(First), ",", Prop(Second), "card"];

    public OneOf<ItIs, ThatCardIs, ItWas> Card { get; set; }

    public TargetQualifier First { get; set; }

    public TargetQualifier Second { get; set; }
}
