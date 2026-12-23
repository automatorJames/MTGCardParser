namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How many colors an object is: "the number of colors that spell is", "the number of colors that creature was".</summary>
/// <exampledoc>Mana Cannons</exampledoc>
/// <examplecapture>the number of colors that spell is</examplecapture>
[Dependent]
public class ColorCountOf : Glyph
{
    public override Nib[] Nibs => ["the number of colors", Prop(Object), Alt("is", "was")];

    public OneOf<ThatStackObject, ThatCard> Object { get; set; }
}
