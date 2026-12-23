namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Canal Courier, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Canal Courier</exampledoc>
/// <examplecapture>whenever this creature and another creature attack different players, this creature can't be blocked this combat</examplecapture>
[Fallback]
public class CanalCourierRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature and another creature attack different players, this creature can't be blocked this combat"];

    // Two creatures can't attack different players with one opponent (a planeswalker is not a player).
    public Ir.IrNode Means => Nothing;
}
