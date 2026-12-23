namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nissa's Pilgrimage, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nissa's Pilgrimage</exampledoc>
/// <examplecapture>spell mastery — if there are two or more instant and/or sorcery cards in your graveyard, search your library for up to three basic forest cards instead of two</examplecapture>
[Fallback]
public class NissasPilgrimageRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spell mastery — if there are two or more instant and/or sorcery cards in your graveyard, search your library for up to three basic forest cards instead of two"];

    // Spell mastery changes a number in the line before it: that line is the condition's two versions, and the spell mastery line is nothing of its own.
    public Ir.IrNode Means => Nothing;
}
