namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nyxborn Hydra, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Nyxborn Hydra</exampledoc>
/// <examplecapture>enchanted creature gets +1/+1 for each +1/+1 counter on this aura and has reach and trample</examplecapture>
[TokenizationOrder(-9)]
public class NyxbornHydraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature gets +1/+1 for each +1/+1 counter on this aura and has reach and trample"];
}
