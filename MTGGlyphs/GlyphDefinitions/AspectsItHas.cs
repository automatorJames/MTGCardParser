namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Kinds or colors one object has: "card types the discarded card has", "colors it is".</summary>
/// <exampledoc>Mount Velus Manticore</exampledoc>
/// <examplecapture>card types the discarded card has</examplecapture>
[Dependent]
public class AspectsItHas : Glyph
{
    public override Nib[] Nibs => [Prop(Aspect), Prop(Object), Alt("has", "have", "is")];

    public CountedAspect Aspect { get; set; }

    public OneOf<HandledObject, ThatCard, ThatCardPhrase, It> Object { get; set; }
}
