namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nemesis Phoenix, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Nemesis Phoenix</exampledoc>
/// <examplecapture>activate only during the declare attackers step and only if you're attacking two or more opponents</examplecapture>
[TokenizationOrder(-1)]
public class NemesisPhoenixRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["activate only during the declare attackers step and only if you're attacking two or more opponents"];
}
