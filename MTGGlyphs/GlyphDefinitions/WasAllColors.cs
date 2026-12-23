namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card or spell of every color: "if that card was all colors, …".</summary>
/// <exampledoc>Jared Carthalion</exampledoc>
/// <examplecapture>that card was all colors</examplecapture>
[Dependent]
public class WasAllColors : Glyph
{
    public override Nib[] Nibs => [Prop(Object), Prop(Tense), "all colors"];

    public OneOf<ThatCard, ThatCardPhrase, ThatStackObject, It> Object { get; set; }

    public StateTense Tense { get; set; }
}
