namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"The discarded card wasn't", "that spell isn't", before the kind it isn't.</summary>
/// <exampledoc>Fell Specter</exampledoc>
/// <examplecapture>the discarded card wasn't</examplecapture>
[Dependent]
public class ObjectIsNot : Glyph
{
    public override Nib[] Nibs => [Prop(Object), Pattern("(?:isn't|wasn't)")];

    public OneOf<HandledObject, ThatStackObject, ThatCard> Object { get; set; }
}
