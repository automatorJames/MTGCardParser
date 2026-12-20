namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phial of Galadriel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Phial of Galadriel</exampledoc>
/// <examplecapture>if you would gain life while you have 5 or less life, you gain twice that much life instead</examplecapture>
[TokenizationOrder(-1)]
public class PhialOfGaladrielRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would gain life while you have 5 or less life, you gain twice that much life instead"];
}
