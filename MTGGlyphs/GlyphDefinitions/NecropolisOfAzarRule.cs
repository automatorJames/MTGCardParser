namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Necropolis of Azar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Necropolis of Azar</exampledoc>
/// <examplecapture>whenever a non-black creature is put into any graveyard from play, put a husk counter on {this}</examplecapture>
[TokenizationOrder(-9)]
public class NecropolisOfAzarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a non-black creature is put into any graveyard from play, put a husk counter on", Nib.This];

    public string Reads => "whenever a nonblack creature dies, put a husk counter on {this}";
}
