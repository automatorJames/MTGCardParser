namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Glorfindel, Dauntless Rescuer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Glorfindel, Dauntless Rescuer</exampledoc>
/// <examplecapture>• glorfindel can't be blocked by more than one creature each combat this turn</examplecapture>
[TokenizationOrder(-1)]
public class GlorfindelDauntlessRescuerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• glorfindel can't be blocked by more than one creature each combat this turn"];

    public string Reads => "• {this} can't be blocked by more than one creature this turn";
}
