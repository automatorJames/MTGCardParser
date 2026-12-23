namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mystic Barrier, held whole with what it means.</summary>
/// <exampledoc>Mystic Barrier</exampledoc>
[Fallback]
public class MysticBarrierRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment enters and at the beginning of your upkeep, choose left or right"];

    // With two players the nearest opponent in either direction is the one opponent, so the choice and the attack limit change nothing.
    public Ir.IrNode Means => Nothing;
}
