namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phial of Galadriel, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Phial of Galadriel</exampledoc>
/// <examplecapture>if you would gain life while you have 5 or less life, you gain twice that much life instead</examplecapture>
[TokenizationOrder(-9)]
public class PhialOfGaladrielRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would gain life while you have 5 or less life, you gain twice that much life instead"];

    public string Reads => "as long as you have 5 or less life, if you would gain life, you gain twice that much life instead";
}
