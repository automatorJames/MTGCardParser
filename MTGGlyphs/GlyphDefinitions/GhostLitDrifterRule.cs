namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ghost-Lit Drifter, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ghost-Lit Drifter</exampledoc>
/// <examplecapture>channel — {x}{u}, discard {this}: x target creatures gain flying until end of turn</examplecapture>
[TokenizationOrder(-1)]
public class GhostLitDrifterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["channel — {x}{u}, discard", Nib.This, ": x target creatures gain flying until end of turn"];
}
