namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards that are of any of several sorts: "that are instant cards, sorcery cards, and/or have an adventure", "that's an instant card, a sorcery card, or a card that has an adventure".</summary>
/// <exampledoc>Candlekeep Inspiration</exampledoc>
/// <examplecapture>that are instant cards, are sorcery cards, and/or have an adventure</examplecapture>
[Dependent]
public class ThatAreOfSorts : Glyph
{
    public override Nib[] Nibs => [Alt("that are", "that's"), Prop(Sorts)];

    public ManyOf<CardSort> Sorts { get; set; }
}
